using UnityEngine;
namespace DeliveryDash
{
    public sealed class DDHintZone : MonoBehaviour
    {
        [TextArea] public string message;
        void OnTriggerEnter(Collider other)
        {
            if(!isActiveAndEnabled || string.IsNullOrEmpty(message)) return;
            var motor=other.GetComponent<DDMotor>();
            if(motor!=null && motor.run!=null && motor.run.State==DDState.Running) motor.run.Notice(message);
        }
    }
}
