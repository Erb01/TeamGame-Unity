using UnityEngine;

namespace DeliveryDash
{
    public enum DDUpgradeType { SpeedBoots, DashCapacitor, ParcelArmor, AeroThrusters }

    // Persistent player progression: XP, Courier Rank, Credits, and 4 multi-tier skills saved via PlayerPrefs.
    public static class DDProgression
    {
        const string Prefix = "DeliveryDash.v7.Prog.";
        public const int MaxUpgradeLevel = 3;

        public static int Credits
        {
            get { return Mathf.Max(0, PlayerPrefs.GetInt(Prefix + "Credits", 100)); }
            set { PlayerPrefs.SetInt(Prefix + "Credits", Mathf.Max(0, value)); PlayerPrefs.Save(); }
        }

        public static int Xp
        {
            get { return Mathf.Max(0, PlayerPrefs.GetInt(Prefix + "Xp", 0)); }
            set { PlayerPrefs.SetInt(Prefix + "Xp", Mathf.Max(0, value)); PlayerPrefs.Save(); }
        }

        public static int CompletedRuns
        {
            get { return Mathf.Max(0, PlayerPrefs.GetInt(Prefix + "Runs", 0)); }
            set { PlayerPrefs.SetInt(Prefix + "Runs", Mathf.Max(0, value)); PlayerPrefs.Save(); }
        }

        // How many maps are open. The first map is always open; each delivery opens the next one.
        public static int UnlockedMaps
        {
            get { return Mathf.Max(1, PlayerPrefs.GetInt(Prefix + "UnlockedMaps", 1)); }
            set { PlayerPrefs.SetInt(Prefix + "UnlockedMaps", Mathf.Max(1, value)); PlayerPrefs.Save(); }
        }

        public static bool IsMapUnlocked(int mapIndex)
        {
            return mapIndex < UnlockedMaps;
        }

        public static void UnlockAfter(int finishedMapIndex)
        {
            if (finishedMapIndex + 2 > UnlockedMaps) UnlockedMaps = finishedMapIndex + 2;
        }

        public static int Rank { get { return 1 + Xp / 250; } }
        public static int XpIntoRank { get { return Xp % 250; } }

        public static int GetLevel(DDUpgradeType type)
        {
            return Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "Upg." + type, 0), 0, MaxUpgradeLevel);
        }

        public static int GetCost(DDUpgradeType type)
        {
            int lv = GetLevel(type);
            if (lv >= MaxUpgradeLevel) return 0;
            return 120 + lv * 140;
        }

        public static bool TryBuyUpgrade(DDUpgradeType type)
        {
            int lv = GetLevel(type);
            if (lv >= MaxUpgradeLevel) return false;
            int cost = GetCost(type);
            if (Credits < cost) return false;
            Credits -= cost;
            PlayerPrefs.SetInt(Prefix + "Upg." + type, lv + 1);
            PlayerPrefs.Save();
            return true;
        }

        public static int AwardDelivery(DDDifficulty difficulty, int medal, float integrity)
        {
            float diffMult = difficulty == DDDifficulty.Easy ? 1.0f : difficulty == DDDifficulty.Normal ? 1.5f : 2.2f;
            int baseCredits = 80 + medal * 45 + Mathf.RoundToInt(integrity * 0.4f);
            int earnedCredits = Mathf.RoundToInt(baseCredits * diffMult);
            int earnedXp = Mathf.RoundToInt((70 + medal * 35) * diffMult);

            Credits += earnedCredits;
            Xp += earnedXp;
            CompletedRuns += 1;
            return earnedCredits;
        }

        // Gameplay stat bonuses from unlocked skills
        public static float SpeedMultiplier { get { return 1f + GetLevel(DDUpgradeType.SpeedBoots) * 0.06f; } }
        public static int BonusDashCharges { get { return GetLevel(DDUpgradeType.DashCapacitor) >= 2 ? 1 : 0; } }
        public static float RechargeTime { get { return Mathf.Max(0.55f, 1.0f - GetLevel(DDUpgradeType.DashCapacitor) * 0.15f); } }
        public static float DamageTakenMultiplier { get { return Mathf.Max(0.60f, 1.0f - GetLevel(DDUpgradeType.ParcelArmor) * 0.12f); } }
        public static float BoostMultiplier { get { return 1f + GetLevel(DDUpgradeType.AeroThrusters) * 0.08f; } }
        public static int BonusSafeCharges { get { return GetLevel(DDUpgradeType.AeroThrusters) >= 3 ? 1 : 0; } }

        public static string UpgradeName(DDUpgradeType type)
        {
            if (type == DDUpgradeType.SpeedBoots) return "Turbo Boots (+6% speed / lv)";
            if (type == DDUpgradeType.DashCapacitor) return "Dash Capacitor (faster recharge, +1 dash at Lv2)";
            if (type == DDUpgradeType.ParcelArmor) return "Reinforced Parcel (-12% damage / lv)";
            return "Aero Thrusters (+8% air boost, +1 shield at Lv3)";
        }
    }
}
