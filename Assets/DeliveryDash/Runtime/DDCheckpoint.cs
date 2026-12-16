using UnityEngine;

namespace DeliveryDash
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class DDCheckpoint : MonoBehaviour
    {
        public int index;
        public DDRun run;

        BoxCollider area;
        Vector3 previous;
        bool tracking;

        void Awake()
        {
            area = GetComponent<BoxCollider>();
        }

        void OnTriggerEnter(Collider other)
        {
            Check(other);
        }

        void OnTriggerStay(Collider other)
        {
            Check(other);
        }

        void Check(Collider other)
        {
            if (run != null && other.GetComponentInParent<DDMotor>() == run.motor) run.Reach(index);
        }

        void LateUpdate()
        {
            if (run == null || run.motor == null || run.State != DDState.Running || run.Paused || run.RespawnPending)
            {
                tracking = false;
                return;
            }

            Vector3 current = run.motor.transform.position + Vector3.up * .9f;
            if (area == null) area = GetComponent<BoxCollider>();

            if (area != null && area.enabled && index == run.Reached)
            {
                Bounds bounds = area.bounds;
                // A swept test also catches a dash between physics trigger callbacks.
                // Teleport-sized jumps (respawn) are ignored; normal movement is much shorter.
                bool crossed = tracking
                    && Vector3.Distance(previous, current) < 8f
                    && DDRules.SegmentHitsBounds(previous, current, bounds);
                if (bounds.Contains(current) || crossed) run.Reach(index);
            }

            previous = current;
            tracking = true;
        }
    }
}
