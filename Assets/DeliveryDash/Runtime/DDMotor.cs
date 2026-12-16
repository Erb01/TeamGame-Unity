using UnityEngine;
using CourierDash.City;

namespace DeliveryDash
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class DDMotor : MonoBehaviour
    {
        public DDRun run;
        public DDFirstPersonCamera view;
        [Header("Movement / metres per second")]
        public float walkSpeed = 8.4f, sprintSpeed = 12.6f, groundAcceleration = 88f, airAcceleration = 38f;
        [Header("Jump")]
        public float gravity = -28f, jumpHeight = 2.35f, doubleJumpHeight = 2.15f;
        [Tooltip("How strongly side wind zones push the courier")] public float WindStrength = 1.7f;
        public float coyoteTime = 0.14f, jumpBuffer = 0.16f;
        [Header("Express Dash / Air Boost")]
        public float dashSpeed = 28f, dashDuration = 0.20f, dashCooldown = 0.32f, boostVelocity = 16.5f;

        public bool Grounded { get { return groundedNow; } }
        public float Speed { get; private set; }
        public float turnSpeed = 900f;
        public float FacingYaw { get { return transform.eulerAngles.y; } }
        public bool AirJumpReady { get { return airJump; } }
        public bool Dashing { get { return dashLeft > 0f; } }

        CharacterController cc;
        DDCourierAvatar avatar;
        Transform support;
        DDObstacle surface;
        Vector3 anchor, planar, dashDirection, conveyor, lastDesiredDir;
        float vertical, clock, lastGround = -100f, bufferedUntil = -100f, dashLeft, cooldown, groundCharge, stepDistance;
        bool airJump = true, jumpPending, launched, groundedNow;
        float launchVelocity, padCooldown;

        public static Vector3 Direction(Vector2 input, float yaw)
        {
            input = Vector2.ClampMagnitude(input, 1f);
            return Quaternion.Euler(0f, yaw, 0f) * new Vector3(input.x, 0f, input.y);
        }
        public static Vector3 DashHeading(Vector2 input, float cameraYaw, float facingYaw, bool thirdPerson)
        {
            return input.sqrMagnitude > .01f ? Direction(input.normalized, cameraYaw)
                : Direction(Vector2.up, thirdPerson ? facingYaw : cameraYaw);
        }
        void Awake()
        {
            cc = GetComponent<CharacterController>();
            avatar = GetComponent<DDCourierAvatar>();
            if (avatar == null) avatar = gameObject.AddComponent<DDCourierAvatar>();
            avatar.Build(transform);
            avatar.SetVisible(DDSettings.ThirdPerson);
        }

        public void SetAvatarVisible(bool visible)
        {
            if (avatar != null) avatar.SetVisible(visible);
        }

        void Update()
        {
            if (run == null || view == null || !run.CanMove || Time.deltaTime <= 0f) return;
            var f = run.Frame;
            float speedMult = DDProgression.SpeedMultiplier;

            if (f.jump)
            {
                bufferedUntil = clock + jumpBuffer;
                jumpPending = true;
            }
            if (f.dash && cooldown <= 0f && run.UseDash())
            {
                dashDirection = DashHeading(f.move, view.Yaw, FacingYaw, DDSettings.ThirdPerson);
                lastDesiredDir = dashDirection;
                dashLeft = dashDuration;
                cooldown = dashCooldown;
                vertical = Mathf.Max(vertical, 0.5f);
                planar = dashDirection * (sprintSpeed * speedMult);
                CPAudio.Play(CPSfx.Dash, 0.55f);
            }
            if (f.boost && run.UseBoost())
            {
                vertical = boostVelocity * DDProgression.BoostMultiplier;
                groundedNow = false;
                lastGround = -100f;
                support = null;
                if (avatar != null) avatar.TriggerFlip();
                CPAudio.Play(CPSfx.Jump, 0.7f, 1.4f);
            }

            if (Grounded && support != null)
            {
                Vector3 carried = support.TransformPoint(anchor) - transform.position;
                if (carried.sqrMagnitude < 100f) cc.Move(carried);
            }

            Vector3 before = transform.position;
            float frameDt = Mathf.Min(Time.deltaTime, 0.1f);
            float left = frameDt;
            while (left > 0.00001f && run.CanMove && !run.RespawnPending)
            {
                float dt = Mathf.Min(left, 1f / 120f);
                left -= dt;
                clock += dt;
                Step(dt, f, speedMult);
            }

            if (support != null) anchor = support.InverseTransformPoint(transform.position);
            Vector3 travelled = transform.position - before;
            Speed = new Vector2(travelled.x, travelled.z).magnitude / Mathf.Max(0.001f, frameDt);

            Vector3 desiredFacing = Dashing ? dashDirection : lastDesiredDir;
            float faceYaw = DDSettings.ThirdPerson && desiredFacing.sqrMagnitude > 0.001f
                ? Mathf.Atan2(desiredFacing.x, desiredFacing.z) * Mathf.Rad2Deg : view.Yaw;
            transform.rotation = Quaternion.Euler(0f, Mathf.MoveTowardsAngle(FacingYaw, faceYaw, turnSpeed * frameDt), 0f);
            if (avatar != null)
            {
                Vector3 faceDir = Dashing ? dashDirection : (lastDesiredDir.sqrMagnitude > 0.001f ? lastDesiredDir : planar);
                avatar.UpdateAvatar(faceDir, Speed, Grounded, Dashing, run.Carrying, frameDt);
            }

            if (Grounded)
            {
                stepDistance += new Vector2(travelled.x, travelled.z).magnitude;
                if (stepDistance > 2.85f) { stepDistance = 0f; CPAudio.Play(CPSfx.Step, 0.22f); }
            }

            if (transform.position.y < run.Map.fallY || Mathf.Abs(transform.position.x) > 260f || transform.position.z < -35f || transform.position.z > 1500f)
                run.RequestRespawn("Fell outside the route", 15f);

            if (run.State == DDState.Ready && Vector3.Distance(transform.position, run.spawn.position) > 17f)
            {
                Teleport(run.spawn.position, run.spawn.eulerAngles.y);
                run.Notice("", "parcel", "E");
            }
        }

        void Step(float dt, CPInputFrame f, float speedMult)
        {
            cooldown = Mathf.Max(0f, cooldown - dt);
            padCooldown = Mathf.Max(0f, padCooldown - dt);
            float landingSpeed = -vertical;
            groundedNow = ProbeGround();
            bool grounded = groundedNow;
            conveyor = grounded && surface != null ? surface.SurfaceVelocity : Vector3.zero;
            support = null;
            surface = null;

            if (grounded)
            {
                if (landingSpeed > 5f) Land(landingSpeed);
                lastGround = clock;
                airJump = true;
                vertical = -2f;
                // Abilities are not restored over time: only Refill pickups restore them.
            }
            else groundCharge = 0f;

            if (jumpPending && clock > bufferedUntil) jumpPending = false;
            DDJumpKind jump = DDRules.Jump(jumpPending, bufferedUntil-clock, grounded, clock-lastGround, coyoteTime, airJump);
            if (jump != DDJumpKind.None) Jump(jump == DDJumpKind.Air);

            Vector3 worldDir = Direction(f.move, view.Yaw);
            if (worldDir.sqrMagnitude > 0.002f) lastDesiredDir = worldDir;

            Vector3 wanted = worldDir * ((f.sprint ? sprintSpeed : walkSpeed) * speedMult);
            float accel = grounded ? (wanted.sqrMagnitude < 0.01f ? groundAcceleration * 1.35f : groundAcceleration) : airAcceleration;
            planar = Vector3.MoveTowards(planar, wanted, accel * dt);

            // Side wind is a direct push, so the courier really drifts and has to steer against it.
            Vector3 wind = run.WindAt(transform.position + Vector3.up);
            Vector3 windPush = new Vector3(wind.x, 0f, wind.z) * WindStrength;

            float fast = Mathf.Min(dt, dashLeft);
            Vector3 displacement = dashDirection * dashSpeed * fast + planar * (dt - fast) + conveyor * dt + windPush * dt;
            float impact = -vertical;
            if (fast <= 0f) vertical = Mathf.Max(-48f, vertical + (gravity + Mathf.Clamp(wind.y, 0f, 21f)) * dt);
            displacement += Vector3.up * vertical * dt;

            launched = false;
            CollisionFlags flags = cc.Move(displacement);
            groundedNow = vertical <= 0f && (flags & CollisionFlags.Below) != 0;
            dashLeft = Mathf.Max(0f, dashLeft - dt);

            if ((flags & CollisionFlags.Above) != 0 && vertical > 0f) vertical = 0f;
            if ((flags & CollisionFlags.Sides) != 0) dashLeft = 0f;

            if (launched)
            {
                groundedNow = false;
                vertical = launchVelocity;
                lastGround = -100f;
                support = null;
                surface = null;
                airJump = true;
            }
            else if ((flags & CollisionFlags.Below) != 0 && vertical < 0f)
            {
                if (!grounded && impact > 5f)
                {
                    Land(impact);
                }
                vertical = -2f;
            }
        }

        void Land(float impact)
        {
            view.Land(impact);
            CPAudio.Play(CPSfx.Land, 0.25f);
            run.Damage(DDRules.LandingDamage(impact), "Hard landing: use Air Boost to reduce a long fall", true);
        }

        bool ProbeGround()
        {
            if (cc == null || !cc.enabled || vertical > .01f) return false;
            float radius = cc.radius * .85f;
            Vector3 feet = transform.TransformPoint(cc.center) - Vector3.up * (cc.height * .5f);
            RaycastHit hit;
            if (Physics.SphereCast(feet + Vector3.up * (radius + .08f), radius,
                Vector3.down, out hit, .22f, ~(1 << 2), QueryTriggerInteraction.Ignore)
                && hit.normal.y >= Mathf.Cos(cc.slopeLimit * Mathf.Deg2Rad))
            {
                support = hit.collider.transform;
                surface = hit.collider.GetComponentInParent<DDObstacle>();
                return true;
            }
            return cc.isGrounded;
        }

        void Jump(bool second)
        {
            jumpPending = false; groundedNow = false;
            vertical = Mathf.Sqrt(-2f * gravity * (second ? doubleJumpHeight : jumpHeight));
            if (second)
            {
                airJump = false;
                if (avatar != null) avatar.TriggerFlip();
            }
            bufferedUntil = lastGround = -100f;
            support = null;
            surface = null;
            CPAudio.Play(CPSfx.Jump, 0.45f, second ? 1.2f : 1f);
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            DDObstacle obstacle = hit.collider.GetComponentInParent<DDObstacle>();
            if (hit.normal.y > 0.55f)
            {
                support = hit.collider.transform;
                surface = obstacle;
                if (obstacle != null && obstacle.kind == DDObstacleKind.JumpPad && padCooldown <= 0f)
                {
                    launched = true;
                    launchVelocity = obstacle.launchSpeed;
                    padCooldown = 0.55f;
                    CPAudio.Play(CPSfx.Jump, 0.6f, 1.3f);
                }
            }
            else
            {
                if (obstacle != null) obstacle.Contact(this);
                if (Dashing && Vector3.Dot(hit.normal, dashDirection) < -0.65f)
                    run.Damage(12f, "Dashed into a wall");
            }
        }

        // Hit by the sliding gate: the courier is thrown back and a little up.
        public void Knockback(Vector3 direction, float force)
        {
            direction.y = 0f;
            planar = direction.normalized * force;
            vertical = 6f;
            dashLeft = 0f;
            groundedNow = false;
            lastGround = -100f;
            support = null;
        }

        public void Teleport(Vector3 position, float yaw)
        {
            if (cc == null) cc = GetComponent<CharacterController>();
            cc.enabled = false;
            transform.position = position;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            cc.enabled = true;
            planar = Vector3.zero;
            lastDesiredDir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            vertical = 0f;
            support = null;
            surface = null;
            dashLeft = cooldown = 0f;
            lastGround = bufferedUntil = -100f;
            airJump = true;
            jumpPending = false; groundedNow = false;
            groundCharge = 0f;
            Speed = 0f;
            padCooldown = 0.4f;
            if (avatar != null) avatar.SnapFacing(yaw);
            if (view != null) view.ResetView(yaw);
        }
    }
}
