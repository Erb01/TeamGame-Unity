using System;
using UnityEngine;

namespace DeliveryDash
{
    public enum DDDifficulty { Easy, Normal, Hard }
    [Serializable] public sealed class DDDifficultySettings
    {
        public string name;
        public bool checkpoints = true;
        public float obstacleSpeed = 1;
        public float damageMultiplier = 1;
    }
    [Serializable] public sealed class DDTargets
    {
        public float gold = 75, silver = 105, bronze = 150, deadline = 180;
    }
    [Serializable] public sealed class DDMapInfo
    {
        public string id, title, district, sceneName, description;
        public DDTargets[] targets;
        public float fallY = -4;
    }
    [CreateAssetMenu(menuName = "Delivery Dash/Campaign")]
    public sealed class DDCampaign : ScriptableObject
    {
        public DDDifficultySettings[] difficulties;
        public DDMapInfo[] maps;
        public string menuScene = "DeliveryDashMenu";
        public int maxDashCharges = 2, maxBoostCharges = 1, maxSafeCharges = 1;
        public float damageProtection = 1.1f;
        public float startCountdown = 3;
    }
}
