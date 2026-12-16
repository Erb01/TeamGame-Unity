using UnityEngine;

namespace CourierDash.City
{
    /// <summary>Crane plates and the site lift. They run whenever the game is not paused,
    /// dwell briefly at both ends (cosine easing) and carry the courier (see CPMotor).</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class CPMovingPlatform : MonoBehaviour
    {
        public CPGame game;
        public Vector3 origin, travel;
        public float period = 4;
        public float phaseOffset;
        float phase;
        public Vector3 Delta { get; private set; }
        public void ResetMotion() { phase = phaseOffset; Place(); Delta = Vector3.zero; }
        void Start() { phase = phaseOffset; Place(); }
        void Update()
        {
            Delta = Vector3.zero;
            if ((game != null && game.Paused) || Time.deltaTime <= 0) return;
            Vector3 old = transform.position;
            phase += Time.deltaTime * Mathf.PI * 2f / Mathf.Max(1, period);
            Place();
            Delta = transform.position - old;
            Physics.SyncTransforms();
        }
        void Place() { transform.localPosition = origin + travel * ((1f - Mathf.Cos(phase)) * 0.5f); }
    }
}
