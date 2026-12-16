using UnityEngine;

namespace CourierDash.City
{
    /// <summary>
    /// A car driving a straight lane and looping. Brakes for red lights at the stop lines, for the car ahead
    /// and for the courier. A moving car knocks the courier down (see CPGame.HitByVehicle).
    /// </summary>
    public sealed class CPVehicle : MonoBehaviour
    {
        public CPGame game;
        public Vector3 start, end;
        public float cruise = 12f, startPhase;
        [Tooltip("0 = avenue lane (stops at z lines), 1 = cross street (stops at x lines)")] public int axis;
        public float[] stopLines = new float[0];
        public float length = 4.5f;
        float distance, speed, honkUntil;
        Vector3 dir;
        float total;
        AudioSource engine;

        public float Speed { get { return speed; } }
        public Vector3 Velocity { get { return dir * speed; } }

        void Start()
        {
            total = Vector3.Distance(start, end);
            dir = total > 0.01f ? (end - start) / total : Vector3.forward;
            distance = Mathf.Repeat(startPhase, 1f) * total;
            speed = cruise * 0.8f;
            Place();
            AudioClip clip = CPAudio.EngineClip;
            if (clip != null)
            {
                engine = gameObject.AddComponent<AudioSource>();
                engine.clip = clip; engine.loop = true; engine.spatialBlend = 1; engine.rolloffMode = AudioRolloffMode.Linear;
                engine.minDistance = 3; engine.maxDistance = 45; engine.volume = 0.45f; engine.dopplerLevel = 0.4f;
                engine.time = Random.Range(0f, clip.length * 0.9f); engine.Play();
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0) { if (engine != null && engine.isPlaying) engine.Pause(); return; }
            if (engine != null && !engine.isPlaying) engine.UnPause();
            float target = cruise;
            float front = Coordinate(transform.position) + length * 0.5f * Sign();

            // Traffic light: stop before the next stop line on red, and on amber if there is room to stop.
            int light = CPTrafficLights.State(axis);
            if (light != 0 && stopLines != null)
            {
                float best = float.MaxValue;
                foreach (float line in stopLines)
                {
                    float ahead = (line - front) * Sign();
                    if (ahead > -0.5f && ahead < best) best = ahead;
                }
                float brakeRoom = speed * speed / (2f * 7f);
                if (best < 40f && (light == 2 || best > brakeRoom)) target = Mathf.Min(target, Mathf.Max(0, (best - 0.5f) * 1.6f));
            }

            // Something ahead: another car, the courier, a pedestrian.
            RaycastHit hit;
            Vector3 origin = transform.position + Vector3.up * 1.0f + dir * (length * 0.5f + 0.3f);
            float look = 4f + speed * 1.1f;
            if (Physics.SphereCast(origin, 0.7f, dir, out hit, look, ~0, QueryTriggerInteraction.Ignore))
            {
                bool courier = hit.collider.GetComponent<CPMotor>() != null;
                target = Mathf.Min(target, Mathf.Max(0, (hit.distance - 1.5f) * 1.4f));
                if (courier && speed > 3 && Time.time > honkUntil)
                {
                    honkUntil = Time.time + 2.5f;
                    CPAudio.PlayAt(CPSfx.Horn, transform.position, 0.8f);
                }
            }

            float accel = target > speed ? 3.2f : 9f;
            speed = Mathf.MoveTowards(speed, target, accel * dt);
            distance += speed * dt;
            if (distance > total) distance -= total;
            Place();
            if (engine != null) engine.pitch = 0.75f + speed / Mathf.Max(1f, cruise) * 0.6f;
        }

        float Sign() { return axis == 0 ? Mathf.Sign(dir.z) : Mathf.Sign(dir.x); }
        float Coordinate(Vector3 p) { return axis == 0 ? p.z : p.x; }

        void Place()
        {
            transform.SetPositionAndRotation(start + dir * distance, Quaternion.LookRotation(dir));
        }

        void OnTriggerEnter(Collider other) { Touch(other); }
        void OnTriggerStay(Collider other) { Touch(other); }
        void Touch(Collider other)
        {
            if (game == null || speed < 2.5f) return;
            CPMotor motor = other.GetComponent<CPMotor>();
            if (motor == null) return;
            // only the car body counts: the courier's feet must be near the car's height and inside its footprint
            Vector3 local = transform.InverseTransformPoint(motor.transform.position);
            if (Mathf.Abs(local.x) > 1.6f || Mathf.Abs(local.z) > length * 0.5f + 0.8f || local.y > 1.6f) return;
            game.HitByVehicle(Velocity, name);
        }
    }
}
