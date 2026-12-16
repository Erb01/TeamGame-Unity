using UnityEngine;

namespace CourierDash.City
{
    public enum CPMoveAction { None, Mantle, Vault, Roll, Stagger, Down }

    [RequireComponent(typeof(CharacterController))]
    public sealed class CPMotor : MonoBehaviour
    {
        public CPGame game;
        public CPCamera orbit;
        public Transform visual, leftArm, rightArm, leftLeg, rightLeg;
        [Tooltip("Animator of the imported character. Without it the primitive limbs are animated procedurally.")]
        public Animator animator;

        [Header("Speed")]
        public float walkSpeed = 7.5f, sprintSpeed = 11f;
        [Tooltip("m/s² while speeding up on the ground")] public float groundAccel = 40f;
        [Tooltip("m/s² while braking or turning on the ground")] public float groundDecel = 48f;
        [Tooltip("m/s² of steering in the air: momentum is mostly kept")] public float airAccel = 10f;

        [Header("Jump")]
        public float jumpHeight = 2.2f, gravity = -28f;
        [Tooltip("Extra gravity while rising with the jump button released: short tap = low jump")]
        public float jumpCutMultiplier = 2.4f;
        public float coyoteTime = 0.1f, jumpBuffer = 0.12f;

        [Header("Dash")]
        public float dashSpeed = 22f, dashDuration = 0.18f, dashCooldown = 1.6f, dashStamina = 20f;

        [Header("Stamina")]
        public float maxStamina = 100f, sprintDrain = 15f, staminaRegen = 24f, regenDelay = 0.6f;

        [Header("Parkour")]
        [Tooltip("Landing faster than this (m/s) is a hard landing; ~4.5 m of drop")] public float hardLandingSpeed = 16f;
        [Tooltip("Press roll this long before touching down to roll out of a hard landing")] public float rollWindow = 0.3f;
        public float maxVaultHeight = 1.7f, maxMantleHeight = 2.4f;

        CharacterController cc;
        CPMovingPlatform groundPlatform;
        Vector3 planar, dashDirection, actionFrom, actionControl, actionTo, actionDir;
        float vertical, lastGround = -100, lastJump = -100, lastRoll = -100, lastSprint = -100;
        float dashLeft, cooldownLeft, slowUntil, nextHit, gait, airTime, actionTime, actionLength;
        float leanX, leanZ, armSwing, legSwing, bob, lastStepSign;
        bool jumpRising, exhausted, wasGrounded = true;
        float downUntil;
        static readonly int SpeedId = Animator.StringToHash("Speed"), GroundedId = Animator.StringToHash("Grounded"),
            VSpeedId = Animator.StringToHash("VSpeed"), JumpId = Animator.StringToHash("Jump"), DownId = Animator.StringToHash("Down");
        Vector3 lastPosition;
        const int Mask = ~((1 << 2) | (1 << CPGame.CanopyLayer));

        public float Speed { get; private set; }
        public float Stamina { get; private set; }
        public float Stamina01 { get { return maxStamina <= 0 ? 0 : Stamina / maxStamina; } }
        public bool Exhausted { get { return exhausted; } }
        public bool Grounded { get { return cc != null && cc.enabled && cc.isGrounded; } }
        public bool Dashing { get { return dashLeft > 0; } }
        public float DashCooldownLeft { get { return cooldownLeft; } }
        public bool Slowed { get { return Time.time < slowUntil; } }
        public CPMoveAction Action { get; private set; }

        void Awake() { cc = GetComponent<CharacterController>(); Stamina = maxStamina; lastPosition = transform.position; }

        void Update()
        {
            if (game == null || !game.CanMove || Time.deltaTime <= 0) return;
            float dt = Time.deltaTime;
            CPInputFrame f = game.Frame;
            cooldownLeft = Mathf.Max(0, cooldownLeft - dt);
            if (f.jump) lastJump = Time.time;
            if (f.roll) lastRoll = Time.time;

            if (Action == CPMoveAction.Down)
            {
                // Knocked down: slide with the impulse, then the game respawns the courier.
                planar = Vector3.MoveTowards(planar, Vector3.zero, 14f * dt);
                vertical = cc.isGrounded ? -2f : Mathf.Max(vertical + gravity * dt, -45f);
                cc.Move((planar + Vector3.up * vertical) * dt);
                if (Time.time >= downUntil) { Action = CPMoveAction.None; game.Recovered(); }
                Finish(dt);
                return;
            }
            if (Action == CPMoveAction.Mantle || Action == CPMoveAction.Vault)
            {
                ScriptedMove(dt);
                Finish(dt);
                return;
            }

            bool grounded = cc.isGrounded;
            if (grounded)
            {
                lastGround = Time.time;
                if (vertical < 0) vertical = -2f;
                if (groundPlatform != null) cc.Move(groundPlatform.Delta);
            }
            groundPlatform = null;

            float yaw = orbit != null ? orbit.Yaw : 0;
            Vector3 input = Quaternion.Euler(0, yaw, 0) * new Vector3(f.move.x, 0, f.move.y);
            bool moving = input.sqrMagnitude > 0.04f;

            // Stamina: sprinting on the ground drains it, resting refills it after a short delay.
            bool sprinting = f.sprint && moving && !exhausted && Action != CPMoveAction.Stagger;
            if (sprinting && grounded) { Stamina -= sprintDrain * dt; lastSprint = Time.time; }
            else if (Time.time - lastSprint > regenDelay) Stamina += staminaRegen * dt;
            Stamina = Mathf.Clamp(Stamina, 0, maxStamina);
            if (Stamina <= 0.01f) exhausted = true;
            else if (exhausted && Stamina >= maxStamina * 0.3f) exhausted = false;

            // Jump with buffer and coyote time. Staggering blocks the jump for a moment.
            if (Action != CPMoveAction.Stagger && Time.time - lastJump <= jumpBuffer && Time.time - lastGround <= coyoteTime && vertical <= 0.01f)
            {
                vertical = Mathf.Sqrt(-2f * gravity * jumpHeight);
                lastGround = lastJump = -100; jumpRising = true; grounded = false;
                if (Action == CPMoveAction.Roll) Action = CPMoveAction.None;
                if (animator != null) animator.SetTrigger(JumpId);
                CPAudio.Play(CPSfx.Jump, 0.55f, Random.Range(0.94f, 1.06f));
            }

            // Automatic vault: a sprinting courier clears low barriers without losing speed.
            if (grounded && sprinting && Action == CPMoveAction.None && planar.magnitude > 5f && TryVault()) { Finish(dt); return; }

            // Dash.
            if (f.dash && game.State == CPRunState.Running && game.DashAvailable && cooldownLeft <= 0 && Action != CPMoveAction.Stagger)
            {
                if (Stamina >= dashStamina)
                {
                    dashDirection = moving ? input.normalized : Quaternion.Euler(0, yaw, 0) * Vector3.forward;
                    dashLeft = dashDuration; cooldownLeft = dashCooldown; Stamina -= dashStamina; lastSprint = Time.time;
                    CPAudio.Play(CPSfx.Dash, 0.7f, 1f);
                    if (orbit != null) orbit.Kick(-0.12f);
                }
                else game.Message("Too tired to dash: let stamina recover.");
            }

            // Horizontal velocity with acceleration instead of instant speed changes.
            float topSpeed = (sprinting ? sprintSpeed : walkSpeed) * (Slowed ? 0.42f : 1f);
            Vector3 target = input * topSpeed;
            float accel;
            if (Action == CPMoveAction.Stagger) { target = Vector3.zero; accel = groundDecel * 1.5f; }
            else if (Action == CPMoveAction.Roll) { target = actionDir * Mathf.Max(planar.magnitude, walkSpeed); accel = groundAccel; }
            else if (!grounded)
            {
                // In the air: keep momentum, steer gently. Releasing the stick does not brake.
                if (!moving) target = planar;
                else if (target.magnitude < planar.magnitude) target = target.normalized * planar.magnitude;
                accel = airAccel;
            }
            else accel = Vector3.Dot(target, planar) > planar.sqrMagnitude * 0.98f && target.sqrMagnitude > 0.01f ? groundAccel : groundDecel;
            planar = Vector3.MoveTowards(planar, target, accel * dt);

            float dashStep = Mathf.Min(dashLeft, dt);
            float ordinaryStep = dt - dashStep;
            if (dashStep > 0) planar = dashDirection * Mathf.Max(sprintSpeed, Vector3.Dot(planar, dashDirection));
            Vector3 displacement = dashDirection * dashSpeed * dashStep + planar * ordinaryStep;
            dashLeft = Mathf.Max(0, dashLeft - dt);

            // Gravity. Releasing jump early cuts the jump short.
            if (vertical <= 0) jumpRising = false;
            float g = gravity;
            if (jumpRising && !f.jumpHeld) g *= jumpCutMultiplier;
            vertical = Mathf.Max(vertical + g * dt, -45f);

            float preVertical = vertical;
            CollisionFlags flags = cc.Move(displacement + Vector3.up * vertical * dt);
            if ((flags & CollisionFlags.Above) != 0 && vertical > 0) vertical = 0;
            if ((flags & CollisionFlags.Sides) != 0) { dashLeft = 0; planar *= 0.92f; }
            bool landed = (flags & CollisionFlags.Below) != 0;
            if (landed)
            {
                if (airTime > 0.08f) Land(Mathf.Max(0, -preVertical), f);
                airTime = 0;
                if (vertical < 0) vertical = -2f;
            }
            else if (!cc.isGrounded)
            {
                airTime += dt;
                // Ledge catch: moving into a wall in the air pulls the courier up onto it.
                if (moving && vertical < 5f && vertical > -16f && TryMantle(input.normalized)) { Finish(dt); return; }
            }

            UpdateAction();
            Vector3 facing = dashStep > 0 ? dashDirection : Action == CPMoveAction.Roll ? actionDir : (planar.sqrMagnitude > 0.4f ? planar : input);
            if (visual != null && facing.sqrMagnitude > 0.001f)
                visualYaw = Quaternion.Slerp(visualYaw, Quaternion.LookRotation(new Vector3(facing.x, 0, facing.z)), 1 - Mathf.Exp(-16 * dt));
            Finish(dt);
        }

        Quaternion visualYaw = Quaternion.identity;

        void Finish(float dt)
        {
            Vector3 delta = transform.position - lastPosition; lastPosition = transform.position;
            Speed = new Vector2(delta.x, delta.z).magnitude / Mathf.Max(dt, 0.0001f);
            if (Speed > 40) Speed = planar.magnitude; // teleports and platform snaps
            if (animator != null) Drive(dt); else Animate(dt);
            if (transform.position.y < -10f) game.Fall();
        }

        void Land(float impact, CPInputFrame f)
        {
            bool timed = game.State == CPRunState.Running || game.State == CPRunState.Ready;
            if (impact > hardLandingSpeed && timed && Action != CPMoveAction.Roll)
            {
                if (Time.time - lastRoll <= rollWindow || f.rollHeld)
                {
                    StartAction(CPMoveAction.Roll, 0.55f);
                    actionDir = planar.sqrMagnitude > 0.5f ? planar.normalized : visualYaw * Vector3.forward;
                    planar = actionDir * Mathf.Max(planar.magnitude * 0.95f, walkSpeed);
                    lastRoll = -100;
                    CPAudio.Play(CPSfx.Roll, 0.7f, 1f);
                    if (orbit != null) orbit.Kick(0.18f);
                    game.Landed(impact, true);
                }
                else
                {
                    StartAction(CPMoveAction.Stagger, 0.5f);
                    planar *= 0.2f; slowUntil = Time.time + 0.65f; dashLeft = 0;
                    CPAudio.Play(CPSfx.HardLand, 0.9f, Random.Range(0.92f, 1.04f));
                    if (orbit != null) orbit.Kick(0.45f);
                    game.Landed(impact, false);
                }
                return;
            }
            float strength = Mathf.InverseLerp(4f, hardLandingSpeed, impact);
            CPAudio.Play(CPSfx.Land, 0.25f + strength * 0.5f, Random.Range(0.95f, 1.08f));
            if (orbit != null) orbit.Kick(strength * 0.18f);
        }

        void StartAction(CPMoveAction action, float length) { Action = action; actionTime = 0; actionLength = length; }
        void UpdateAction()
        {
            if (Action != CPMoveAction.Roll && Action != CPMoveAction.Stagger) return;
            actionTime += Time.deltaTime;
            if (actionTime >= actionLength) Action = CPMoveAction.None;
        }

        bool TryVault()
        {
            Vector3 dir = planar.normalized;
            Vector3 feet = transform.position;
            float reach = cc.radius + 0.35f + planar.magnitude * 0.07f;
            RaycastHit wall;
            if (!Physics.Raycast(feet + Vector3.up * 0.45f, dir, out wall, reach, Mask, QueryTriggerInteraction.Ignore)) return false;
            if (Mathf.Abs(wall.normal.y) > 0.3f || Vector3.Dot(dir, -wall.normal) < 0.6f) return false;
            RaycastHit top;
            Vector3 probe = wall.point + dir * 0.2f + Vector3.up * (maxVaultHeight + 0.5f);
            if (!Physics.Raycast(probe, Vector3.down, out top, maxVaultHeight + 0.4f, Mask, QueryTriggerInteraction.Ignore)) return false;
            float height = top.point.y - feet.y;
            if (height < 0.35f || height > maxVaultHeight || top.normal.y < 0.7f) return false;
            // Find the far side. A long block is a ledge: step up onto it instead of jumping over.
            RaycastHit far;
            Vector3 back = wall.point + dir * 3f; back.y = feet.y + 0.45f;
            bool thin = Physics.Raycast(back, -dir, out far, 3f, Mask, QueryTriggerInteraction.Ignore) && far.collider == wall.collider;
            Vector3 landing = thin ? far.point + dir * (cc.radius + 0.45f) : top.point + dir * (cc.radius + 0.3f);
            if (thin) landing.y = feet.y; else landing.y = top.point.y + 0.02f;
            if (Blocked(landing)) return false;
            Vector3 apex = new Vector3((wall.point.x + landing.x) * 0.5f, top.point.y + 0.15f, (wall.point.z + landing.z) * 0.5f);
            BeginScripted(CPMoveAction.Vault, apex, landing, thin ? 0.36f : 0.3f);
            actionDir = dir;
            Stamina = Mathf.Max(0, Stamina - 5f);
            CPAudio.Play(CPSfx.Vault, 0.6f, Random.Range(0.95f, 1.05f));
            return true;
        }

        bool TryMantle(Vector3 dir)
        {
            Vector3 feet = transform.position;
            RaycastHit wall;
            if (!Physics.Raycast(feet + Vector3.up * 1.3f, dir, out wall, cc.radius + 0.5f, Mask, QueryTriggerInteraction.Ignore)
                && !Physics.Raycast(feet + Vector3.up * 0.7f, dir, out wall, cc.radius + 0.5f, Mask, QueryTriggerInteraction.Ignore)) return false;
            if (Mathf.Abs(wall.normal.y) > 0.3f || Vector3.Dot(dir, -wall.normal) < 0.5f) return false;
            Vector3 inward = -new Vector3(wall.normal.x, 0, wall.normal.z).normalized;
            RaycastHit top;
            Vector3 probe = wall.point + inward * 0.3f; probe.y = feet.y + maxMantleHeight + 0.3f;
            if (!Physics.Raycast(probe, Vector3.down, out top, maxMantleHeight - 0.3f, Mask, QueryTriggerInteraction.Ignore)) return false;
            float height = top.point.y - feet.y;
            if (height < 0.6f || height > maxMantleHeight || top.normal.y < 0.7f) return false;
            Vector3 landing = top.point + inward * (cc.radius + 0.25f); landing.y = top.point.y + 0.02f;
            if (Blocked(landing)) return false;
            Vector3 lift = new Vector3(feet.x, top.point.y + 0.2f, feet.z) + inward * 0.1f;
            BeginScripted(CPMoveAction.Mantle, lift, landing, 0.22f + height * 0.1f);
            actionDir = inward;
            planar = inward * Mathf.Min(planar.magnitude, walkSpeed * 0.6f);
            CPAudio.Play(CPSfx.Grab, 0.6f, Random.Range(0.95f, 1.05f));
            return true;
        }

        bool Blocked(Vector3 feet)
        {
            float r = cc.radius * 0.95f;
            return Physics.CheckCapsule(feet + Vector3.up * (r + 0.08f), feet + Vector3.up * (cc.height - r), r, Mask, QueryTriggerInteraction.Ignore);
        }

        void BeginScripted(CPMoveAction action, Vector3 through, Vector3 to, float length)
        {
            StartAction(action, length);
            actionFrom = transform.position; actionTo = to;
            // Quadratic Bezier control point chosen so the curve passes through 'through' at t = 0.5.
            actionControl = 2f * through - 0.5f * (actionFrom + actionTo);
            vertical = 0; dashLeft = 0; jumpRising = false;
            cc.enabled = false;
            if (animator != null) animator.SetTrigger(JumpId);
        }

        void ScriptedMove(float dt)
        {
            actionTime += dt;
            float t = Mathf.Clamp01(actionTime / Mathf.Max(0.01f, actionLength));
            float s = Action == CPMoveAction.Mantle ? Mathf.SmoothStep(0, 1, t) : t;
            float u = 1 - s;
            transform.position = u * u * actionFrom + 2 * u * s * actionControl + s * s * actionTo;
            if (actionDir.sqrMagnitude > 0.01f)
                visualYaw = Quaternion.Slerp(visualYaw, Quaternion.LookRotation(actionDir), 1 - Mathf.Exp(-20 * dt));
            if (t >= 1)
            {
                transform.position = actionTo;
                cc.enabled = true;
                Action = CPMoveAction.None;
                vertical = -2f; airTime = 0; lastGround = Time.time;
                lastPosition = transform.position;
                if (orbit != null) orbit.Kick(0.08f);
            }
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (hit.normal.y > 0.55f) groundPlatform = hit.collider.GetComponent<CPMovingPlatform>();
            if (game == null || game.State != CPRunState.Running || Mathf.Abs(hit.normal.y) > 0.6f) return;
            CPPedestrian person = hit.collider.GetComponent<CPPedestrian>();
            if (person != null && planar.magnitude > 4.5f && Time.time >= nextHit)
            {
                nextHit = Time.time + 1f; slowUntil = Time.time + 0.5f; planar *= 0.35f;
                StartAction(CPMoveAction.Stagger, 0.3f);
                person.Bump(); game.PedestrianBump();
                return;
            }
            if (hit.collider.GetComponent<CPObstacle>() != null && Time.time >= nextHit)
            {
                slowUntil = Time.time + 0.7f;
                nextHit = Time.time + 1f;
                dashLeft = 0;
                planar *= 0.25f;
                StartAction(CPMoveAction.Stagger, 0.35f);
                CPAudio.Play(CPSfx.Hit, 0.9f, Random.Range(0.92f, 1.05f));
                if (orbit != null) orbit.Kick(0.25f);
                game.ObstacleHit();
            }
        }

        // Procedural animation: run cycle with body bob and lean, air poses, vault, mantle, roll and stagger.
        void Animate(float dt)
        {
            if (visual == null) return;
            float speed01 = Mathf.Clamp01(Speed / sprintSpeed);
            bool grounded = Grounded;
            float k = 1 - Mathf.Exp(-14 * dt);
            float wantArm = 0, wantLeg = 0, wantLeanX = 0, wantLeanZ = 0, wantBob = 0, legOffset = 0;
            float pitch = 0;

            if (Action == CPMoveAction.Mantle)
            {
                float t = Mathf.Clamp01(actionTime / actionLength);
                wantArm = Mathf.Lerp(-165, -40, t); legOffset = -35; wantLeanX = 18;
            }
            else if (Action == CPMoveAction.Vault)
            {
                wantArm = -70; legOffset = -60; wantLeanX = 10; wantLeanZ = 28;
            }
            else if (Action == CPMoveAction.Roll)
            {
                float t = Mathf.Clamp01(actionTime / actionLength);
                pitch = Mathf.SmoothStep(0, 360, t); wantArm = -90; legOffset = -70;
            }
            else if (Action == CPMoveAction.Stagger)
            {
                wantArm = 35; wantLeanX = -14; legOffset = -15; wantBob = -0.18f;
            }
            else if (!grounded)
            {
                wantArm = vertical > 0 ? -60 : -110; legOffset = vertical > 0 ? -45 : -10;
                wantLeg = vertical > 0 ? 25 : 10; wantLeanX = 6;
            }
            else
            {
                gait += Speed * dt * 1.55f;
                float s = Mathf.Sin(gait);
                wantArm = s * (20 + 35 * speed01); wantLeg = s * (15 + 32 * speed01);
                wantBob = Mathf.Abs(Mathf.Cos(gait)) * 0.07f * speed01;
                wantLeanX = speed01 * 9f + (Slowed ? -4 : 0);
                float sign = Mathf.Sign(s);
                if (Speed > 1.2f && sign != lastStepSign) CPAudio.Play(CPSfx.Step, 0.18f + 0.3f * speed01, Random.Range(0.9f, 1.12f));
                lastStepSign = sign;
            }
            armSwing = Mathf.Lerp(armSwing, wantArm, k); legSwing = Mathf.Lerp(legSwing, wantLeg, k);
            leanX = Mathf.Lerp(leanX, wantLeanX, k); leanZ = Mathf.Lerp(leanZ, wantLeanZ, k); bob = Mathf.Lerp(bob, wantBob, k);
            float legBase = Action == CPMoveAction.None && grounded ? 0 : legOffset;
            float armBase = Action == CPMoveAction.None && grounded ? 0 : armSwing;
            if (Action == CPMoveAction.None && grounded) { Limb(leftArm, armSwing); Limb(rightArm, -armSwing); }
            else { Limb(leftArm, armBase); Limb(rightArm, armBase * 0.9f); }
            Limb(leftLeg, legBase - legSwing); Limb(rightLeg, legBase + legSwing);

            Quaternion tilt = Quaternion.Euler(leanX + pitch, 0, leanZ);
            Quaternion rotation = visualYaw * tilt;
            Vector3 hip = Vector3.up * 0.75f;
            visual.rotation = rotation;
            visual.position = transform.position + hip - rotation * hip + Vector3.up * bob;
        }
        static void Limb(Transform t, float angle) { if (t != null) t.localRotation = Quaternion.Euler(angle, 0, 0); }

        /// <summary>Hit by a car: fall over, slide a little, get up at the last checkpoint.</summary>
        public void KnockDown(Vector3 push)
        {
            if (Action == CPMoveAction.Down) return;
            if (!cc.enabled) { cc.enabled = true; }
            Action = CPMoveAction.Down; downUntil = Time.time + 1.5f;
            push.y = 0; planar = push.normalized * Mathf.Clamp(push.magnitude * 0.6f, 3f, 9f);
            vertical = 4f; dashLeft = 0;
            if (planar.sqrMagnitude > 0.1f) visualYaw = Quaternion.LookRotation(-planar);
            if (animator != null) animator.SetBool(DownId, true);
            if (orbit != null) orbit.Kick(0.6f);
        }

        // Animator-driven character: parameters for the generated controller, plus whole-body lean and the roll flip.
        void Drive(float dt)
        {
            if (visual == null) return;
            bool grounded = Action == CPMoveAction.Down || Grounded || Action == CPMoveAction.Roll || Action == CPMoveAction.Stagger;
            animator.SetFloat(SpeedId, Action == CPMoveAction.Stagger ? 0 : Speed, 0.08f, dt);
            animator.SetBool(GroundedId, grounded && Action != CPMoveAction.Mantle && Action != CPMoveAction.Vault);
            animator.SetFloat(VSpeedId, vertical);
            animator.SetBool(DownId, Action == CPMoveAction.Down);
            if (wasGrounded && !grounded && vertical < -1f && Action == CPMoveAction.None) animator.SetTrigger(JumpId); // ran off a ledge
            wasGrounded = grounded;
            if (grounded && Speed > 1.2f && Action == CPMoveAction.None)
            {
                gait += Speed * dt * 1.45f;
                float sign = Mathf.Sign(Mathf.Sin(gait));
                if (sign != lastStepSign) CPAudio.Play(CPSfx.Step, 0.16f + 0.3f * Mathf.Clamp01(Speed / sprintSpeed), Random.Range(0.9f, 1.12f));
                lastStepSign = sign;
            }
            float k = 1 - Mathf.Exp(-12 * dt);
            float pitch = 0, wantLean = 0, wantRoll = 0;
            if (Action == CPMoveAction.Roll) pitch = Mathf.SmoothStep(0, 360, Mathf.Clamp01(actionTime / actionLength));
            else if (Action == CPMoveAction.Vault) wantRoll = 22;
            else if (Action == CPMoveAction.Stagger) wantLean = -12;
            else if (grounded && Action == CPMoveAction.None) wantLean = Mathf.Clamp01(Speed / sprintSpeed) * 5f;
            leanX = Mathf.Lerp(leanX, wantLean, k); leanZ = Mathf.Lerp(leanZ, wantRoll, k);
            Quaternion rotation = visualYaw * Quaternion.Euler(leanX + pitch, 0, leanZ);
            Vector3 hip = Vector3.up * 0.75f;
            visual.rotation = rotation;
            visual.position = transform.position + hip - rotation * hip;
        }

        public void Teleport(Vector3 position, bool newAttempt)
        {
            if (cc == null) cc = GetComponent<CharacterController>();
            cc.enabled = false; transform.position = position; cc.enabled = true;
            vertical = 0; Speed = 0; dashLeft = 0; lastGround = lastJump = lastRoll = -100;
            planar = Vector3.zero; airTime = 0; jumpRising = false; Action = CPMoveAction.None; wasGrounded = true;
            if (animator != null) { animator.Rebind(); animator.SetBool(DownId, false); }
            groundPlatform = null; slowUntil = 0; lastPosition = position;
            if (newAttempt) { cooldownLeft = 0; nextHit = 0; Stamina = maxStamina; exhausted = false; }
            visualYaw = Quaternion.identity;
            if (visual != null) { visual.rotation = Quaternion.identity; visual.position = position; }
            if (orbit != null) orbit.Snap(true);
        }
    }
}
