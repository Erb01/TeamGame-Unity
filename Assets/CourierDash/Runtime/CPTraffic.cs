using UnityEngine;

namespace CourierDash.City
{
    /// <summary>
    /// One global light cycle for every crossing. Avenue cars drive while the cross streets wait, and the
    /// sidewalk crossings along the avenue are green at the same time (cross-street cars are stopped).
    /// Uses scaled time, so the cycle freezes with the pause.
    /// </summary>
    public static class CPTrafficLights
    {
        public const float Green = 9f, Amber = 2.5f, Cycle = 2 * (Green + Amber);
        static float clock;
        static int lastFrame = -1;
        public static float Clock
        {
            get
            {
                if (Time.frameCount != lastFrame) { lastFrame = Time.frameCount; clock = Mathf.Repeat(clock + Time.deltaTime, Cycle); }
                return clock;
            }
        }
        /// <summary>0 = green, 1 = amber, 2 = red for the given axis (0 avenue, 1 cross streets).</summary>
        public static int State(int axis)
        {
            float t = Mathf.Repeat(Clock - (axis == 0 ? 0 : Green + Amber), Cycle);
            return t < Green ? 0 : t < Green + Amber ? 1 : 2;
        }
        /// <summary>Seconds until this axis turns green (0 if green).</summary>
        public static float UntilGreen(int axis)
        {
            float t = Mathf.Repeat(Clock - (axis == 0 ? 0 : Green + Amber), Cycle);
            return t < Green ? 0 : Cycle - t;
        }
        public static void Reset() { clock = 0; }
    }
}
