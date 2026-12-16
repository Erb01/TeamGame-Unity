using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace DeliveryDash
{
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(Camera))]
    public sealed class DDFirstPersonCamera : MonoBehaviour
    {
        public DDRun run;
        public DDMotor motor;
        public float eyeHeight = 1.62f;
        public float Yaw { get; private set; }

        float targetYaw, targetPitch, pitch;
        float bobTime, kick, roll, shake, currentDist;
        Camera lens;

        void Awake()
        {
            lens = GetComponent<Camera>();
            lens.nearClipPlane = 0.045f;
            lens.layerCullSpherical = true;
            currentDist = DDSettings.CameraDistance;
        }

        void Update()
        {
            if (run == null || motor == null || !run.CanLook) return;

            if (run.Frame.cameraToggle) ToggleMode();

            var f = run.Frame;
            float sens = DDSettings.Sensitivity;
            float dt = Time.deltaTime;

            if (DDSettings.ThirdPerson && Mathf.Abs(f.zoom) > 0.01f)
                DDSettings.CameraDistance -= f.zoom * 0.45f;

            targetYaw += f.mouse.x * sens + f.stick.x * 165f * dt;
            float pitchDelta = (DDSettings.Invert ? 1f : -1f) * (f.mouse.y * sens + f.stick.y * 135f * dt);
            float minPitch = DDSettings.ThirdPerson ? -38f : -86f;
            float maxPitch = DDSettings.ThirdPerson ? 68f : 86f;
            targetPitch = Mathf.Clamp(targetPitch + pitchDelta, minPitch, maxPitch);

            float smooth = DDSettings.MouseSmoothing;
            if (smooth <= 0.01f)
            {
                Yaw = targetYaw;
                pitch = targetPitch;
            }
            else
            {
                float rate = Mathf.Lerp(95f, 26f, smooth);
                float k = 1f - Mathf.Exp(-rate * dt);
                Yaw = Mathf.Lerp(Yaw, targetYaw, k);
                pitch = Mathf.Lerp(pitch, targetPitch, k);
            }
        }

        public void ToggleMode()
        {
            DDSettings.ThirdPerson = !DDSettings.ThirdPerson;
            targetPitch = Mathf.Clamp(targetPitch, DDSettings.ThirdPerson ? -38f : -86f, DDSettings.ThirdPerson ? 68f : 86f);
            kick = roll = shake = 0f;
            if (run != null) run.Notice("", DDSettings.ThirdPerson ? "courier" : "eye", "V");
        }

        void LateUpdate()
        {
            if (run == null || motor == null || run.menuOnly || run.Paused) return;
            float dt = Time.deltaTime;

            bobTime += motor.Speed * dt;
            kick = Mathf.MoveTowards(kick, 0f, dt * 2.4f);
            shake = Mathf.MoveTowards(shake, 0f, dt * 3.8f);

            bool thirdPerson = DDSettings.ThirdPerson;
            motor.SetAvatarVisible(thirdPerson);

            Vector3 shakeOffset = Vector3.zero;
            if (DDSettings.Effects && shake > 0.001f)
            {
                float s = shake * 0.08f;
                shakeOffset = new Vector3(
                    Mathf.Sin(Time.unscaledTime * 55f) * s,
                    Mathf.Cos(Time.unscaledTime * 63f) * s,
                    0f);
            }

            // No side tilt: the camera stays level when the courier moves left or right.
            roll = 0f;

            Quaternion rot = Quaternion.Euler(pitch, Yaw, roll);

            if (thirdPerson)
            {
                Vector3 pivot = motor.transform.position + Vector3.up * (eyeHeight + 0.15f - (DDSettings.Effects ? kick * 0.6f : 0f));
                float desiredDist = DDSettings.CameraDistance;
                Vector3 backDir = rot * Vector3.back;

                // Prevent camera from clipping into walls/buildings
                RaycastHit hit;
                if (Physics.SphereCast(pivot, 0.24f, backDir, out hit, desiredDist, ~(1 << 2), QueryTriggerInteraction.Ignore))
                    desiredDist = Mathf.Max(0f, hit.distance - 0.15f);

                // Move in fast and out slowly, so side rails do not make the camera jump.
                float distanceRate = desiredDist < currentDist ? 18f : 3f;
                currentDist = Mathf.Lerp(currentDist, desiredDist, 1f - Mathf.Exp(-distanceRate * dt));
                motor.SetAvatarVisible(currentDist > 0.65f);
                Vector3 camPos = pivot + backDir * currentDist + shakeOffset;
                transform.SetPositionAndRotation(camPos, rot);
            }
            else
            {
                float bob = DDSettings.Bob && motor.Grounded && run.CanMove
                    ? Mathf.Sin(bobTime * 1.85f) * 0.022f
                    : 0f;
                Vector3 camPos = motor.transform.position
                    + Vector3.up * (eyeHeight + bob - (DDSettings.Effects ? kick : 0f))
                    + shakeOffset;
                transform.SetPositionAndRotation(camPos, rot);
            }

            float speedBonus = DDSettings.Effects && run.CanMove ? Mathf.Clamp(motor.Speed - 10.5f, 0f, 7f) : 0f;
            float dashBonus = DDSettings.Effects && motor.Dashing ? 7.5f : 0f;
            float targetFov = DDSettings.Fov + speedBonus + dashBonus;
            lens.fieldOfView = Mathf.Lerp(lens.fieldOfView, targetFov, 1f - Mathf.Exp(-12f * dt));
        }

        public void ResetView(float yaw)
        {
            Yaw = targetYaw = yaw;
            pitch = targetPitch = DDSettings.ThirdPerson ? 14f : 0f;
            kick = roll = shake = bobTime = 0f;
            currentDist = DDSettings.CameraDistance;
        }

        public void Land(float speed)
        {
            if (DDSettings.Effects) kick = Mathf.Min(0.11f, speed * 0.0032f);
        }

        public void Shake(float intensity)
        {
            if (DDSettings.Effects) shake = Mathf.Clamp01(Mathf.Max(shake, intensity));
        }
    }
}
