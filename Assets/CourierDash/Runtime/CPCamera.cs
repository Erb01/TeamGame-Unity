using UnityEngine;
namespace CourierDash.City
{
    [DefaultExecutionOrder(-50)]
    public sealed class CPCamera : MonoBehaviour
    {
        public Transform target;
        public CPGame game;
        public float sensitivity = 0.12f, distance = 5.7f, baseFov = 70f;
        public bool invertY, speedFov, cameraMotion = true;
        public LayerMask collisionMask = ~(1 << 2);
        public float Yaw { get; private set; }
        float pitch = 13, kick, kickVelocity;
        Vector3 focus;
        bool initialized;
        Camera lens;

        void Awake()
        {
            lens = GetComponent<Camera>();
            sensitivity = PlayerPrefs.GetFloat("CDParkour.Sensitivity", 0.12f);
            invertY = PlayerPrefs.GetInt("CDParkour.InvertY", 0) == 1;
            speedFov = PlayerPrefs.GetInt("CDParkour.SpeedFov", 0) == 1;
            cameraMotion = PlayerPrefs.GetInt("CDParkour.CameraMotion", 1) == 1;
            baseFov = Mathf.Clamp(PlayerPrefs.GetFloat("CDParkour.Fov", 70f), 55f, 95f);
        }

        void Update()
        {
            if (game == null || !game.CanMove) return;
            CPInputFrame f = game.Frame;
            Yaw += f.mouse.x * sensitivity + f.stick.x * 145f * Time.deltaTime;
            float dy = f.mouse.y * sensitivity + f.stick.y * 145f * Time.deltaTime;
            pitch = Mathf.Clamp(pitch + (invertY ? dy : -dy), -18, 65);
            distance = Mathf.Clamp(distance - f.zoom * 0.5f, 3.5f, 8);
        }

        /// <summary>Short downward dip of the camera (landing, hit). Negative values push it forward a little (dash).</summary>
        public void Kick(float amount) { if (cameraMotion) kickVelocity += amount * 9f; }

        public void Snap(bool resetAngles)
        {
            if (target == null) return;
            if (resetAngles) { Yaw = 0; pitch = 13; }
            kick = kickVelocity = 0;
            focus = target.position + Vector3.up * 1.4f; initialized = true; Place();
        }

        void LateUpdate()
        {
            if (game == null) return;
            if (lens == null) lens = GetComponent<Camera>();
            if (game.State == CPRunState.Title || game.State == CPRunState.Selection) { Flyover(); return; }
            if (target == null || !game.CanMove) return;
            float dt = Time.deltaTime;
            // Damped spring for the landing dip.
            kickVelocity += (-kick * 120f - kickVelocity * 16f) * dt;
            kick = Mathf.Clamp(kick + kickVelocity * dt, -0.25f, 0.6f);
            Vector3 wanted = target.position + Vector3.up * (1.4f - kick);
            focus = initialized ? Vector3.Lerp(focus, wanted, 1 - Mathf.Exp(-28 * dt)) : wanted;
            initialized = true; Place();
            float bonus = speedFov && game.motor != null ? Mathf.Clamp(game.motor.Speed - 7.5f, 0, 9) : 0;
            if (speedFov && game.motor != null && game.motor.Dashing) bonus += 6;
            lens.fieldOfView = Mathf.Lerp(lens.fieldOfView, baseFov + bonus, 1 - Mathf.Exp(-8 * dt));
        }

        // Slow cinematic orbit over the active district, used behind the menus (timeScale is 0 there).
        void Flyover()
        {
            float t = Time.unscaledTime;
            Vector3 center = new Vector3(12, 5, 130 + Mathf.Sin(t * 0.04f) * 100);
            float angle = t * 0.05f;
            Vector3 offset = new Vector3(Mathf.Sin(angle) * 55, 26 + Mathf.Sin(t * 0.11f) * 6, Mathf.Cos(angle) * 55);
            Vector3 position = center + offset;
            Quaternion rotation = Quaternion.LookRotation(center - position);
            float k = 1 - Mathf.Exp(-3f * Mathf.Min(Time.unscaledDeltaTime, 0.1f));
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, position, k), Quaternion.Slerp(transform.rotation, rotation, k));
            lens.fieldOfView = Mathf.Lerp(lens.fieldOfView, 55f, k);
            initialized = false;
        }

        void Place()
        {
            Quaternion rotation = Quaternion.Euler(pitch, Yaw, 0);
            Vector3 back = rotation * Vector3.back;
            float length = distance;
            RaycastHit hit;
            if (Physics.SphereCast(focus, 0.24f, back, out hit, distance, collisionMask, QueryTriggerInteraction.Ignore))
                length = Mathf.Max(0.15f, hit.distance - 0.08f);
            transform.SetPositionAndRotation(focus + back * length, rotation);
        }

        public void SaveSettings()
        {
            PlayerPrefs.SetFloat("CDParkour.Sensitivity", sensitivity);
            PlayerPrefs.SetInt("CDParkour.InvertY", invertY ? 1 : 0);
            PlayerPrefs.SetInt("CDParkour.SpeedFov", speedFov ? 1 : 0);
            PlayerPrefs.SetInt("CDParkour.CameraMotion", cameraMotion ? 1 : 0);
            PlayerPrefs.SetFloat("CDParkour.Fov", baseFov);
            PlayerPrefs.Save();
        }
    }
}
