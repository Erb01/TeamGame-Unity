using UnityEngine;

namespace CourierDash.City
{
    /// <summary>Signal head. axis = -1: pedestrian signal along the avenue (green while cross-street cars are stopped).
    /// axis = 0 / 1: car signal for the avenue / the cross streets (red, amber, green).</summary>
    public sealed class CPSignal : MonoBehaviour
    {
        public int axis = -1;
        public Renderer red, amber, green;
        public Material redOn, redOff, amberOn, amberOff, greenOn, greenOff;
        int shown = -1;
        void Update()
        {
            int state; // 0 green, 1 amber, 2 red
            if (axis < 0)
            {
                int crossCars = CPTrafficLights.State(1);
                bool flash = crossCars == 2 && CPTrafficLights.UntilGreen(1) < 2.5f && Mathf.Repeat(Time.time, 0.5f) < 0.25f;
                state = crossCars == 2 ? (flash ? 3 : 0) : 2;
            }
            else state = CPTrafficLights.State(axis);
            if (state == shown) return;
            shown = state;
            if (green != null) green.sharedMaterial = state == 0 ? greenOn : greenOff;
            if (amber != null) amber.sharedMaterial = state == 1 ? amberOn : amberOff;
            if (red != null) red.sharedMaterial = state == 2 ? redOn : redOff;
        }
    }
}
