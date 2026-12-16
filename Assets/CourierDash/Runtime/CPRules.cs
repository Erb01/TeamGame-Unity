using System;

namespace CourierDash.City
{
    // Pure rules: no scene, input, UI or persistence dependencies.
    public static class CPRules
    {
        public const float ObstacleDamage = 12f, FallDamage = 15f, VehicleDamage = 30f, PedestrianDamage = 5f;

        public static int Medal(float elapsed, float limit, float gold, float silver)
        {
            if (float.IsNaN(elapsed) || elapsed < 0 || elapsed >= limit) return 0;
            if (elapsed <= gold) return 3;
            if (elapsed <= silver) return 2;
            return 1;
        }

        /// <summary>A badly damaged parcel (below 50%) can never earn gold, however fast it was.</summary>
        public static int Medal(float elapsed, float limit, float gold, float silver, float condition)
        {
            int medal = Medal(elapsed, limit, gold, silver);
            return condition < 50f && medal > 2 ? 2 : medal;
        }

        public static int Score(float remaining)
        {
            if (float.IsNaN(remaining) || remaining <= 0) return 0;
            return (int)Math.Floor(remaining * 100.0);
        }

        /// <summary>Time score scaled by parcel condition: 100% keeps all points, 0% keeps half.</summary>
        public static int Score(float remaining, float condition)
        {
            if (float.IsNaN(condition)) return 0;
            double c = Math.Max(0, Math.Min(100, condition)) / 100.0;
            return (int)Math.Floor(Score(remaining) * (0.5 + 0.5 * c));
        }

        /// <summary>Damage for a hard landing without a roll. Impact speed in m/s.</summary>
        public static float LandingDamage(float impact, float hardLandingSpeed)
        {
            if (float.IsNaN(impact) || impact <= hardLandingSpeed) return 0;
            return Math.Min(35f, 8f + (impact - hardLandingSpeed) * 2.5f);
        }

        /// <summary>Customer rating, 1 to 5. Damage and a last-second arrival lower it.</summary>
        public static int Rating(float condition, float remaining, float limit)
        {
            int stars = 5;
            if (condition < 90) stars--;
            if (condition < 70) stars--;
            if (condition < 45) stars--;
            if (limit > 0 && remaining / limit < 0.15f) stars--;
            return Math.Max(1, stars);
        }

        public static int UnlockedAfter(int currentlyUnlocked, int completedIndex, int count)
        {
            return Math.Min(count, Math.Max(currentlyUnlocked, completedIndex + 2));
        }

        public static bool CanDeliver(bool running, bool carrying, int reached, int required, float remaining)
        {
            return running && carrying && reached == required && remaining > 0;
        }

        public static string MedalName(int medal)
        {
            return medal == 3 ? "GOLD" : medal == 2 ? "SILVER" : medal == 1 ? "BRONZE" : "NONE";
        }
    }
}
