using UnityEngine;
using CourierDash.City;

namespace DeliveryDash
{
    public sealed class DDPickup : MonoBehaviour
    {
        [Tooltip("0 = Dash; 1 = Air Boost; 2 = Safe Landing; 3 = refill all")]
        public int ability;
        public DDRun run;
        public Transform visual;
        public float respawnSeconds = 6;

        float readyAt = -1;
        bool taken;
        Vector3 origin;

        void Awake()
        {
            if (visual != null) origin = visual.localPosition;
        }

        void Update()
        {
            if (run == null || run.Paused || visual == null) return;
            if (taken && run.Elapsed >= readyAt) ResetState();
            if (!taken)
            {
                visual.localPosition = origin + Vector3.up * (Mathf.Sin(run.ObstacleClock * 2) * .14f);
                visual.localRotation = Quaternion.Euler(0, run.ObstacleClock * 60, 0);
            }
        }

        void OnTriggerEnter(Collider other)
        {
            Collect(other);
        }

        void OnTriggerStay(Collider other)
        {
            Collect(other);
        }

        void Collect(Collider other)
        {
            if (taken || run == null || run.Paused || run.State != DDState.Running) return;
            if (other.GetComponent<DDMotor>() == null) return;

            taken = true;
            readyAt = run.Elapsed + Mathf.Max(1, respawnSeconds);
            run.Refill(ability);
            if (visual != null) visual.gameObject.SetActive(false);
            CPAudio.Play(CPSfx.Pickup, .5f);
            run.Notice("+", AbilityIcon());
        }

        // Icon for the short HUD message after a pickup.
        string AbilityIcon()
        {
            if (ability == 0) return "dash";
            if (ability == 1) return "boost";
            if (ability == 2) return "safe";
            return "plus";
        }

        public void ResetState()
        {
            taken = false;
            readyAt = -1;
            if (visual != null)
            {
                visual.gameObject.SetActive(true);
                visual.localPosition = origin;
            }
        }
    }
}
