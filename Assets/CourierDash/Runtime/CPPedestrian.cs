using UnityEngine;

namespace CourierDash.City
{
    /// <summary>Walks back and forth along a sidewalk segment, pauses at the ends,
    /// stops when something is right in front and stumbles back when the courier runs into it.</summary>
    public sealed class CPPedestrian : MonoBehaviour
    {
        public CPGame game;
        public Animator animator;
        public Vector3 a, b;
        public float speed = 1.3f, startPhase;
        float t, wait, bumpedUntil, current;
        bool toB = true;

        void Start()
        {
            t = Mathf.Repeat(startPhase, 1f); toB = startPhase < 0.5f;
            transform.position = Vector3.Lerp(a, b, t);
            Face();
            if (animator != null) { animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms; }
        }

        void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0) return;
            float length = Mathf.Max(0.1f, Vector3.Distance(a, b));
            float target = speed;
            if (Time.time < bumpedUntil || wait > 0) target = 0;
            else
            {
                Vector3 dir = (toB ? b - a : a - b) / length;
                if (Physics.Raycast(transform.position + Vector3.up * 1.0f, dir, 1.3f, ~0, QueryTriggerInteraction.Ignore)) target = 0;
            }
            wait = Mathf.Max(0, wait - dt);
            current = Mathf.MoveTowards(current, target, 3f * dt);
            t += (toB ? 1 : -1) * current * dt / length;
            if (t >= 1 || t <= 0) { t = Mathf.Clamp01(t); toB = !toB; wait = Random.Range(0.8f, 2.5f); }
            transform.position = Vector3.Lerp(a, b, t);
            Face();
            if (animator != null) animator.SetFloat("Speed", current);
        }

        void Face()
        {
            Vector3 dir = toB ? b - a : a - b; dir.y = 0;
            if (dir.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 1 - Mathf.Exp(-6f * Time.deltaTime));
        }

        public void Bump()
        {
            if (Time.time < bumpedUntil) return;
            bumpedUntil = Time.time + 1.6f; current = 0;
            CPAudio.PlayAt(CPSfx.Bump, transform.position, 0.8f);
        }
    }
}
