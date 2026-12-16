using UnityEngine;

namespace DeliveryDash
{
    public enum DDObstacleKind { MovingPlatform, DisappearingPlatform, RotatingBeam, LaserGate, Press, Conveyor, JumpPad, Wind }

    // One script for all eight course obstacles. The cycle depends only on the run clock,
    // so every obstacle is in a predictable state after a restart or a checkpoint respawn.
    [DefaultExecutionOrder(-200)]
    public sealed class DDObstacle : MonoBehaviour
    {
        public DDObstacleKind kind;
        [HideInInspector] public DDRun run;

        [Header("Collision and feedback")]
        public Collider solid, zone;
        public Renderer bodyRenderer;
        public Transform movingPart;
        public TextMesh statusLabel;
        public Transform[] stripes;

        [Header("Deterministic cycle")]
        [Min(.5f)] public float period = 6;
        [Range(0, 1)] public float warningFraction = .18f;
        public float phaseOffset;
        public float damage = 24;

        [Header("Moving platform: offsets from its starting position")]
        public Vector3[] localWaypoints = { Vector3.zero, new Vector3(0, 0, 6) };
        public float travelSpeed = 2.5f, dwellSeconds = .7f;

        [Header("Rotating beam / press")]
        public float rotationSpeed = 55, pressHeight = 4;

        [Header("Conveyor / jump pad / wind")]
        public float beltSpeed = 4, launchSpeed = 18;
        public Vector3 windForce = new Vector3(4, 10, 0);

        public bool Active { get; private set; }

        public Vector3 SurfaceVelocity
        {
            get
            {
                if (kind != DDObstacleKind.Conveyor) return Vector3.zero;
                float speed = run != null ? run.Profile.obstacleSpeed : 1;
                return transform.forward * beltSpeed * speed;
            }
        }

        Vector3 origin, partOrigin;
        Quaternion rotation;
        MaterialPropertyBlock propertyBlock;
        bool initialized;

        void Awake()
        {
            Initialize();
        }

        void Initialize()
        {
            if (initialized) return;
            initialized = true;
            origin = transform.localPosition;
            rotation = transform.localRotation;
            if (movingPart != null) partOrigin = movingPart.localPosition;
            propertyBlock = new MaterialPropertyBlock();
        }

        void Update()
        {
            if (run == null || run.Paused) return;
            if (run.State == DDState.Running) Evaluate(run.ObstacleClock);
        }

        // Used by DDLifts: the platform gets a new start point, a new route and speed.
        public void SetPath(Vector3 worldStart, Vector3[] waypoints, float speed, float dwell)
        {
            Initialize();
            transform.position = worldStart;
            origin = transform.localPosition;
            localWaypoints = waypoints;
            travelSpeed = speed;
            dwellSeconds = dwell;
            Evaluate(0);
        }

        public void ResetState()
        {
            Initialize();
            Evaluate(0);
            Physics.SyncTransforms();
        }

        void Evaluate(float clock)
        {
            float phase = DDRules.Cycle(clock, period, phaseOffset);
            Active = false;

            if (kind == DDObstacleKind.MovingPlatform)
            {
                transform.localPosition = origin + rotation * SamplePath(localWaypoints, clock + phaseOffset, travelSpeed, dwellSeconds);
                Label("");
            }
            else if (kind == DDObstacleKind.DisappearingPlatform)
            {
                bool visible = phase < .70f;
                bool warning = visible && phase >= .70f - Mathf.Clamp(warningFraction, .1f, .3f);
                if (solid != null) solid.enabled = visible;
                if (bodyRenderer != null) bodyRenderer.enabled = visible;
                Tint(warning ? new Color(1, .5f, .1f) : new Color(.25f, .85f, .8f));
                if (movingPart != null)
                {
                    Vector3 shake = warning ? Vector3.up * Mathf.Sin(clock * 20) * .04f : Vector3.zero;
                    movingPart.localPosition = partOrigin + shake;
                }
                // Show how many seconds are left, so the player understands the platform will vanish.
                float secondsToVanish = (.70f - phase) * period;
                float secondsToReturn = (1f - phase) * period;
                // Only the number of seconds: the colour of the platform already shows the state.
                Label(!visible ? Mathf.CeilToInt(secondsToReturn).ToString()
                    : warning ? "!" : Mathf.CeilToInt(secondsToVanish).ToString());
            }
            else if (kind == DDObstacleKind.RotatingBeam)
            {
                if (movingPart != null) movingPart.localRotation = Quaternion.Euler(0, clock * rotationSpeed, 0);
                Active = true;
                Label("");
            }
            else if (kind == DDObstacleKind.LaserGate || kind == DDObstacleKind.Press)
            {
                // First half of the cycle is always a generous safe window, even on Hard.
                float warningLength = Mathf.Clamp(warningFraction, .1f, .25f);
                bool warning = phase >= .5f && phase < .5f + warningLength;
                Active = phase >= .5f + warningLength;
                if (zone != null) zone.enabled = Active;
                Label(Active ? "X" : warning ? "!" : "");
                Tint(Active ? new Color(1, .12f, .2f) : warning ? new Color(1, .65f, .1f) : new Color(.2f, 1, .7f));

                if (kind == DDObstacleKind.LaserGate && movingPart != null)
                    movingPart.gameObject.SetActive(Active || warning);

                if (kind == DDObstacleKind.Press && movingPart != null)
                {
                    float down = Active ? Mathf.Clamp01((phase - .5f - warningFraction) * 18) : 0;
                    movingPart.localPosition = partOrigin + Vector3.up * (pressHeight * (1 - down));
                }
            }
            else if (kind == DDObstacleKind.Conveyor)
            {
                Label(">>>");
                if (stripes != null)
                {
                    for (int i = 0; i < stripes.Length; i++)
                    {
                        if (stripes[i] == null) continue;
                        stripes[i].localPosition = new Vector3(0, .08f, Mathf.Repeat(clock * beltSpeed + i * 1.6f, 6.4f) - 3.2f);
                    }
                }
            }
            else if (kind == DDObstacleKind.JumpPad)
            {
                Label("^");
            }
            else if (kind == DDObstacleKind.Wind)
            {
                Label(">>>");
                if (stripes != null)
                {
                    for (int i = 0; i < stripes.Length; i++)
                    {
                        if (stripes[i] == null) continue;
                        stripes[i].localPosition = new Vector3(Mathf.Repeat(clock * 3 + i * 2, 8) - 4, .4f + i * .45f, 0);
                    }
                }
            }

            // Moving colliders must be synced so the courier does not fall through them.
            if (kind == DDObstacleKind.MovingPlatform || kind == DDObstacleKind.RotatingBeam || kind == DDObstacleKind.Press)
                Physics.SyncTransforms();
        }

        // Ping-pong along the waypoints with a short stop at every point.
        public static Vector3 SamplePath(Vector3[] points, float time, float speed, float dwell)
        {
            if (points == null || points.Length < 2) return Vector3.zero;
            speed = Mathf.Max(.1f, speed);
            dwell = Mathf.Max(0, dwell);

            float length = 0;
            for (int i = 1; i < points.Length; i++)
                length += Vector3.Distance(points[i - 1], points[i]) / speed + dwell;
            if (length <= 0) return points[0];

            float t = Mathf.Repeat(Mathf.Max(0, time), length * 2);
            bool reverse = t >= length;
            if (reverse) t -= length;

            for (int step = 0; step < points.Length - 1; step++)
            {
                int a = reverse ? points.Length - 1 - step : step;
                int b = reverse ? a - 1 : a + 1;
                if (t <= dwell) return points[a];
                t -= dwell;

                float duration = Vector3.Distance(points[a], points[b]) / speed;
                if (t <= duration) return Vector3.Lerp(points[a], points[b], duration <= 0 ? 1 : t / duration);
                t -= duration;
            }
            return reverse ? points[0] : points[points.Length - 1];
        }

        void OnTriggerEnter(Collider other)
        {
            Trigger(other);
        }

        void OnTriggerStay(Collider other)
        {
            Trigger(other);
        }

        void Trigger(Collider other)
        {
            DDMotor motor = other.GetComponent<DDMotor>();
            if (motor != null) Contact(motor);
        }

        public void Contact(DDMotor motor)
        {
            if (!Active || run == null || motor == null || run.Paused || run.State != DDState.Running) return;

            if (kind == DDObstacleKind.LaserGate)
            {
                run.Damage(damage, "Laser gate was active: wait for GO");
            }
            else if (kind == DDObstacleKind.Press)
            {
                run.Damage(damage, "Press struck: cross during GO");
                if (run.State == DDState.Running) run.RequestRespawn("Press impact", 0);
            }
            else if (kind == DDObstacleKind.RotatingBeam)
            {
                run.Damage(damage, "Rotating beam contact: time your jump over the beam");
            }
        }

        void Label(string text)
        {
            if (statusLabel != null && statusLabel.text != text) statusLabel.text = text;
        }

        void Tint(Color color)
        {
            if (bodyRenderer == null) return;
            bodyRenderer.GetPropertyBlock(propertyBlock);
            propertyBlock.SetColor("_Color", color);
            propertyBlock.SetColor("_BaseColor", color);
            bodyRenderer.SetPropertyBlock(propertyBlock);
        }
    }
}
