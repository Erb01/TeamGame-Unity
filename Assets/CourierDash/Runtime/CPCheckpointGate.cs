using UnityEngine;
namespace CourierDash.City
{
    public sealed class CPCheckpointGate : MonoBehaviour
    {
        public CPGame game;
        public int index;
        void OnTriggerEnter(Collider other) { Try(other); }
        void OnTriggerStay(Collider other) { Try(other); }
        void Try(Collider other)
        {
            CPMotor motor = other.GetComponent<CPMotor>();
            if (motor != null && game != null) game.Checkpoint(index, motor.transform.position);
        }
    }
}
