using UnityEngine;

namespace CourierDash.City
{
    public static class CPProgress
    {
        const string Prefix = "CourierDash.City.v4.";
        public static int Unlocked { get { return Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "Unlocked", 1), 1, 3); } }
        public static bool DashUnlocked { get { return PlayerPrefs.GetInt(Prefix + "Dash", 0) == 1; } }
        public static int LastRoute { get { return Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "Last", 0), 0, Unlocked - 1); } }
        public static int Deliveries { get { return PlayerPrefs.GetInt(Prefix + "Deliveries", 0); } }
        public static float BestTime(string route) { return PlayerPrefs.GetFloat(Prefix + route + ".Time", -1f); }
        public static int BestMedal(string route) { return PlayerPrefs.GetInt(Prefix + route + ".Medal", 0); }
        public static int BestScore(string route) { return PlayerPrefs.GetInt(Prefix + route + ".Score", 0); }
        public static int BestRating(string route) { return PlayerPrefs.GetInt(Prefix + route + ".Rating", 0); }

        public static void Select(int route)
        {
            PlayerPrefs.SetInt(Prefix + "Last", route);
            PlayerPrefs.Save();
        }

        public static void Complete(CPLevel route, int index, int count, float elapsed, int score, int medal, int rating)
        {
            if (medal <= 0) return;
            float previous = BestTime(route.routeId);
            if (previous < 0 || elapsed < previous) PlayerPrefs.SetFloat(Prefix + route.routeId + ".Time", elapsed);
            PlayerPrefs.SetInt(Prefix + route.routeId + ".Score", Mathf.Max(BestScore(route.routeId), score));
            PlayerPrefs.SetInt(Prefix + route.routeId + ".Medal", Mathf.Max(BestMedal(route.routeId), medal));
            PlayerPrefs.SetInt(Prefix + route.routeId + ".Rating", Mathf.Max(BestRating(route.routeId), rating));
            PlayerPrefs.SetInt(Prefix + "Unlocked", CPRules.UnlockedAfter(Unlocked, index, count));
            PlayerPrefs.SetInt(Prefix + "Dash", 1);
            PlayerPrefs.SetInt(Prefix + "Deliveries", Deliveries + 1);
            PlayerPrefs.Save();
        }

        /// <summary>Erases records, unlocks and dash. Settings are kept.</summary>
        public static void ResetAll(CPLevel[] routes)
        {
            if (routes != null)
                foreach (CPLevel r in routes)
                    if (r != null)
                        foreach (string key in new[] { ".Time", ".Score", ".Medal", ".Rating" }) PlayerPrefs.DeleteKey(Prefix + r.routeId + key);
            foreach (string key in new[] { "Unlocked", "Dash", "Last", "Deliveries" }) PlayerPrefs.DeleteKey(Prefix + key);
            PlayerPrefs.Save();
        }
    }

    /// <summary>Settings that do not belong to the camera: sound, graphics, hints.</summary>
    public static class CPSettings
    {
        public static float Volume { get { return Mathf.Clamp01(PlayerPrefs.GetFloat("CDParkour.Volume", 0.8f)); } set { PlayerPrefs.SetFloat("CDParkour.Volume", Mathf.Clamp01(value)); AudioListener.volume = Mathf.Clamp01(value); } }
        public static bool Hints { get { return PlayerPrefs.GetInt("CDParkour.Hints", 1) == 1; } set { PlayerPrefs.SetInt("CDParkour.Hints", value ? 1 : 0); } }
        public static int Quality
        {
            get { return Mathf.Clamp(PlayerPrefs.GetInt("CDParkour.Quality", QualitySettings.GetQualityLevel()), 0, Mathf.Max(0, QualitySettings.names.Length - 1)); }
            set
            {
                int count = QualitySettings.names.Length; if (count == 0) return;
                int level = ((value % count) + count) % count;
                PlayerPrefs.SetInt("CDParkour.Quality", level); QualitySettings.SetQualityLevel(level, true);
            }
        }
        public static void Apply()
        {
            AudioListener.volume = Volume;
            if (PlayerPrefs.HasKey("CDParkour.Quality") && QualitySettings.names.Length > 0 && Quality != QualitySettings.GetQualityLevel())
                QualitySettings.SetQualityLevel(Quality, true);
        }
        public static void Save() { PlayerPrefs.Save(); }
    }
}
