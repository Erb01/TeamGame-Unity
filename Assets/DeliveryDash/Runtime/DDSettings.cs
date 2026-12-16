using UnityEngine;
using CourierDash.City;

namespace DeliveryDash
{
    public static class DDSettings
    {
        const string Prefix = "DeliveryDash.v7.Settings.";

        public static int Character
        {
            get { return DDCharacters.Clamp(PlayerPrefs.GetInt(Prefix+"Character",0)); }
            set { PlayerPrefs.SetInt(Prefix+"Character",DDCharacters.Clamp(value)); Save(); }
        }

        public static float Sensitivity
        {
            get { return Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "Sensitivity", 0.12f), 0.02f, 0.60f); }
            set { PlayerPrefs.SetFloat(Prefix + "Sensitivity", Mathf.Clamp(value, 0.02f, 0.60f)); Save(); }
        }
        public static float MouseSmoothing
        {
            get { return Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "MouseSmoothing", 0.20f)); }
            set { PlayerPrefs.SetFloat(Prefix + "MouseSmoothing", Mathf.Clamp01(value)); Save(); }
        }
        public static bool ThirdPerson
        {
            get { return PlayerPrefs.GetInt(Prefix + "ThirdPerson", 1) == 1; }
            set { PlayerPrefs.SetInt(Prefix + "ThirdPerson", value ? 1 : 0); Save(); }
        }
        public static float CameraDistance
        {
            get { return Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "CameraDistance", 4.6f), 2.5f, 8.0f); }
            set { PlayerPrefs.SetFloat(Prefix + "CameraDistance", Mathf.Clamp(value, 2.5f, 8.0f)); Save(); }
        }
        public static float Fov
        {
            get { return Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "Fov", 84f), 65f, 110f); }
            set { PlayerPrefs.SetFloat(Prefix + "Fov", Mathf.Clamp(value, 65f, 110f)); Save(); }
        }
        public static bool HighVisuals
        {
            get { return PlayerPrefs.GetInt(Prefix + "HighVisuals", 1) == 1; }
            set { PlayerPrefs.SetInt(Prefix + "HighVisuals", value ? 1 : 0); Save(); }
        }
        public static bool Ghost
        {
            get { return PlayerPrefs.GetInt(Prefix + "Ghost", 1) == 1; }
            set { PlayerPrefs.SetInt(Prefix + "Ghost", value ? 1 : 0); Save(); }
        }
        public static bool Briefing
        {
            get { return PlayerPrefs.GetInt(Prefix + "Briefing", 1) == 1; }
            set { PlayerPrefs.SetInt(Prefix + "Briefing", value ? 1 : 0); Save(); }
        }
        public static bool Bob
        {
            get { return PlayerPrefs.GetInt(Prefix + "Bob", 0) == 1; }
            set { PlayerPrefs.SetInt(Prefix + "Bob", value ? 1 : 0); Save(); }
        }
        public static bool Effects
        {
            get { return PlayerPrefs.GetInt(Prefix + "Effects", 1) == 1; }
            set { PlayerPrefs.SetInt(Prefix + "Effects", value ? 1 : 0); Save(); }
        }
        public static bool Invert
        {
            get { return PlayerPrefs.GetInt(Prefix + "Invert", 0) == 1; }
            set { PlayerPrefs.SetInt(Prefix + "Invert", value ? 1 : 0); Save(); }
        }
        public static float Volume
        {
            get { return CPSettings.Volume; }
            set { CPSettings.Volume = value; Save(); }
        }
        public static DDDifficulty Difficulty
        {
            get { return (DDDifficulty)Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "Difficulty", 1), 0, 2); }
            set { PlayerPrefs.SetInt(Prefix + "Difficulty", (int)value); Save(); }
        }

        public static bool Fullscreen
        {
            get { return PlayerPrefs.GetInt(Prefix + "Fullscreen", 1) == 1; }
            set { PlayerPrefs.SetInt(Prefix + "Fullscreen", value ? 1 : 0); Save(); ApplyScreen(); }
        }

        // Fixed list of common 16:9 sizes. Sizes bigger than the monitor are skipped.
        static readonly Vector2Int[] Resolutions =
        {
            new Vector2Int(1280, 720), new Vector2Int(1600, 900),
            new Vector2Int(1920, 1080), new Vector2Int(2560, 1440)
        };

        public static int ResolutionIndex
        {
            get { return Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "Resolution", 2), 0, Resolutions.Length - 1); }
            set
            {
                int count = Resolutions.Length;
                int step = value < ResolutionIndex ? -1 : 1;
                int index = ((value % count) + count) % count;
                int monitorWidth = Screen.currentResolution.width;
                // Skip sizes that are wider than the monitor.
                for (int i = 0; i < count && Resolutions[index].x > monitorWidth; i++)
                    index = (index + step + count) % count;
                PlayerPrefs.SetInt(Prefix + "Resolution", index);
                Save();
                ApplyScreen();
            }
        }

        public static string ResolutionName
        {
            get { Vector2Int size = Resolutions[ResolutionIndex]; return size.x + " x " + size.y; }
        }

        public static string QualityName
        {
            get { string[] names = QualitySettings.names; return names.Length == 0 ? "-" : names[CPSettings.Quality]; }
        }

        public static void ChangeQuality(int delta)
        {
            CPSettings.Quality = CPSettings.Quality + delta;
            Save();
        }

        // Called once when a scene starts, so the saved screen settings are used again after a restart.
        public static void ApplyScreen()
        {
            if (Application.isEditor) return;
            Vector2Int size = Resolutions[ResolutionIndex];
            FullScreenMode mode = Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (Screen.width != size.x || Screen.height != size.y || Screen.fullScreenMode != mode)
                Screen.SetResolution(size.x, size.y, mode);
        }

        public static void Save() { PlayerPrefs.Save(); }
    }

    public static class DDRecords
    {
        static string Key(string map, DDDifficulty difficulty) { return "DeliveryDash.v7.Record." + map + "." + difficulty; }
        public static float Time(string map, DDDifficulty difficulty) { return PlayerPrefs.GetFloat(Key(map, difficulty) + ".Time", -1f); }
        public static int Medal(string map, DDDifficulty difficulty) { return PlayerPrefs.GetInt(Key(map, difficulty) + ".Medal", 0); }
        public static float Integrity(string map, DDDifficulty difficulty) { return PlayerPrefs.GetFloat(Key(map, difficulty) + ".Integrity", 0f); }

        public static void Save(string map, DDDifficulty difficulty, float time, int medal, float integrity, int falls)
        {
            string key = Key(map, difficulty);
            if (DDRules.Better(time, Time(map, difficulty)))
            {
                PlayerPrefs.SetFloat(key + ".Time", time);
                PlayerPrefs.SetFloat(key + ".Integrity", integrity);
                PlayerPrefs.SetInt(key + ".Falls", falls);
            }
            PlayerPrefs.SetInt(key + ".Medal", Mathf.Max(medal, Medal(map, difficulty)));
            PlayerPrefs.Save();
        }
    }
}
