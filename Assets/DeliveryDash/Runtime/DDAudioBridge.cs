using UnityEngine;
using CourierDash.City;
namespace DeliveryDash
{
    [RequireComponent(typeof(CPAudio))]
    public sealed class DDAudioBridge : MonoBehaviour
    {
        public DDRun run;
        CPAudio sound;
        void Awake() { sound = GetComponent<CPAudio>(); }
        void Update()
        {
            if (run == null) return;
            sound.externalRunning = run.CanMove;
            sound.externalPaused = run.Paused;
            sound.externalSpeed = run.motor != null ? run.motor.Speed : 0;
        }
    }
}
