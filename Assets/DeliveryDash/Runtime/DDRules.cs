using System;
using UnityEngine;

namespace DeliveryDash
{
    public enum DDJumpKind
    {
        None,
        Ground,
        Air
    }

    // Pure rules shared by the game and the editor checks.
    public static class DDRules
    {
        public static DDJumpKind Jump(bool pending, float bufferRemaining, bool grounded, float sinceGround, float coyote, bool airReady)
        {
            if (!pending || bufferRemaining < 0f) return DDJumpKind.None;
            if (grounded || sinceGround <= coyote) return DDJumpKind.Ground;
            return airReady ? DDJumpKind.Air : DDJumpKind.None;
        }
        public static bool CanReachCheckpoint(bool running, bool paused, bool hasMotor, int index, int reached, int count)
        { return running && !paused && hasMotor && index >= 0 && index < count && index == reached; }
        public static int RecoveryIndex(int reached, int count, bool enabled)
        { return enabled && count > 0 && reached > 0 ? Math.Min(reached, count) - 1 : -1; }
        public static bool SegmentHitsBounds(Vector3 from, Vector3 to, Bounds bounds)
        {
            if (bounds.Contains(from) || bounds.Contains(to)) return true;
            Vector3 delta = to - from;
            float length = delta.magnitude, hit;
            return length > .0001f && bounds.IntersectRay(new Ray(from, delta / length), out hit) && hit <= length;
        }
        public static bool Finite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }
        public static int Medal(float elapsed, float gold, float silver, float bronze)
        {
            if (!Finite(elapsed) || elapsed < 0) return 0;
            return elapsed <= gold ? 3 : elapsed <= silver ? 2 :
                elapsed <= bronze                          ? 1 :
                                                             0;
        }
        public static bool Expired(float elapsed, float deadline)
        { return deadline > 0 && elapsed >= deadline; }
        public static bool CanDeliver(bool running, bool carrying, int reached, int required, float integrity, float elapsed, float deadline)
        { return running && carrying && reached == required && Finite(integrity) && integrity > 0 && Finite(elapsed) && elapsed >= 0 && !Expired(elapsed, deadline); }
        public static bool Better(float candidate, float previous)
        { return Finite(candidate) && candidate >= 0 && (previous < 0 || candidate < previous); }
        public static float LandingDamage(float speed)
        { return !Finite(speed) || speed <= 24 ? 0 : Math.Min(35, (speed - 24) * 2.5f + 8); }
        public static string MedalName(int value)
        { return value == 3 ? "GOLD" : value == 2 ? "SILVER" :
                value == 1                        ? "BRONZE" :
                                                    "DELIVERED"; }
        public static float Cycle(float clock, float period, float offset)
        {
            float p = Math.Max(0.5f, period);
            float x = (clock + offset) % p;
            return (x < 0 ? x + p : x) / p;
        }
    }
}
