using System;
using UnityEditor;
using UnityEngine;

namespace CourierDash.City.Editor
{
    public static class CPCityValidation
    {
        static int checks;

        [MenuItem("Tools/Courier Dash/Validate Scene and Rules")]
        public static void Validate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play Mode before validating."); return; }
            checks = 0;
            try
            {
                Rules();
#if UNITY_2023_1_OR_NEWER
                CPGame game = UnityEngine.Object.FindFirstObjectByType<CPGame>();
#else
                CPGame game = UnityEngine.Object.FindObjectOfType<CPGame>();
#endif
                Check(game != null, "Open Generated/AlmatyCity first (Tools > Courier Dash > Open City Scene).");
                Check(game.motor != null && game.orbit != null && game.parcel != null, "Courier, camera and parcel references");
                Check(game.motor.game == game && game.motor.orbit == game.orbit, "Courier references");
                Check(game.orbit.game == game && game.orbit.target == game.motor.transform, "Camera references");
                Check(game.motor.animator != null && game.motor.animator.runtimeAnimatorController != null, "Courier Animator with controller");
                Check(game.levels != null && game.levels.Length == 3, "Three routes");
                Check(Camera.allCamerasCount == 1, "One camera");
                Check(game.motor.hardLandingSpeed > Mathf.Sqrt(-2f * game.motor.gravity * game.motor.jumpHeight) + 1f, "A jump on flat ground is never a hard landing");
#if UNITY_2023_1_OR_NEWER
                int cars = UnityEngine.Object.FindObjectsByType<CPVehicle>(FindObjectsSortMode.None).Length;
                int people = UnityEngine.Object.FindObjectsByType<CPPedestrian>(FindObjectsSortMode.None).Length;
#else
                int cars = UnityEngine.Object.FindObjectsOfType<CPVehicle>().Length;
                int people = UnityEngine.Object.FindObjectsOfType<CPPedestrian>().Length;
#endif
                Check(cars >= 20, "Traffic present (" + cars + " cars)");
                Check(people >= 5, "Pedestrians present (" + people + ")");

                bool[] active = new bool[game.levels.Length];
                for (int i = 0; i < active.Length; i++) active[i] = game.levels[i].gameObject.activeSelf;
                bool motorActive = game.motor.gameObject.activeSelf;
                game.motor.gameObject.SetActive(false);
                try
                {
                    for (int i = 0; i < game.levels.Length; i++)
                    {
                        for (int j = 0; j < game.levels.Length; j++) game.levels[j].gameObject.SetActive(i == j);
                        CPLevel level = game.levels[i]; Physics.SyncTransforms();
                        Check(level.spawn != null && level.pickup != null && level.delivery != null, level.title + ": spawn, pickup, delivery");
                        Check(level.goldTime > 0 && level.silverTime > level.goldTime && level.timeLimit > level.silverTime, level.title + ": medal thresholds");
                        Check(level.checkpoints != null && level.checkpoints.Length == 3, level.title + ": three checkpoints");
                        Check(level.GetComponentsInChildren<CPCheckpointGate>(true).Length == 3, level.title + ": checkpoint triggers");
                        ClearLanding(level.spawn, level.title); ClearLanding(level.pickup, level.title); ClearLanding(level.delivery, level.title);
                        foreach (CPCheckpoint cp in level.checkpoints)
                        {
                            Check(cp.street != null && cp.roof != null, level.title + ": respawn references");
                            ClearLanding(cp.street, level.title); ClearLanding(cp.roof, level.title);
                        }
                    }
                }
                finally
                {
                    for (int i = 0; i < active.Length; i++) game.levels[i].gameObject.SetActive(active[i]);
                    game.motor.gameObject.SetActive(motorActive);
                    Physics.SyncTransforms();
                }
                Debug.Log("Courier Dash: " + checks + " checks passed. Now run the Play Mode tests in Docs/prototype_v4/TEST_PLAN.csv.");
            }
            catch (Exception error) { Debug.LogError("Courier Dash validation failed: " + error.Message); }
        }

        static void ClearLanding(Transform point, string route)
        {
            int mask = ~((1 << 2) | (1 << CPGame.CanopyLayer)); Vector3 foot = point.position;
            Check(!Physics.CheckCapsule(foot + Vector3.up * 0.36f, foot + Vector3.up * 1.6f, 0.3f, mask, QueryTriggerInteraction.Ignore), route + " / " + point.name + ": free space for the courier");
            RaycastHit hit;
            Check(Physics.Raycast(foot + Vector3.up * 0.5f, Vector3.down, out hit, 0.9f, mask, QueryTriggerInteraction.Ignore), route + " / " + point.name + ": ground beneath feet");
            Check(hit.normal.y > 0.7f, route + " / " + point.name + ": walkable surface");
        }

        static void Rules()
        {
            Check(CPRules.Medal(34, 90, 34, 51) == 3 && CPRules.Medal(34.01f, 90, 34, 51) == 2, "Gold threshold");
            Check(CPRules.Medal(51, 90, 34, 51) == 2 && CPRules.Medal(51.01f, 90, 34, 51) == 1, "Silver threshold");
            Check(CPRules.Medal(90, 90, 34, 51) == 0 && CPRules.Medal(float.NaN, 90, 34, 51) == 0, "Timeout and invalid time");
            Check(CPRules.Score(0) == 0 && CPRules.Score(2) == 200, "Score from remaining time");
            Check(CPRules.UnlockedAfter(1, 0, 3) == 2 && CPRules.UnlockedAfter(2, 1, 3) == 3 && CPRules.UnlockedAfter(3, 0, 3) == 3, "Unlocks");
            Check(CPRules.CanDeliver(true, true, 3, 3, 0.01f) && !CPRules.CanDeliver(true, true, 2, 3, 50) && !CPRules.CanDeliver(true, true, 3, 3, 0), "Delivery conditions");
            Check(CPRules.Score(2, 100) == 200 && CPRules.Score(2, 0) == 100, "Parcel condition scales score");
            Check(CPRules.Medal(30, 90, 34, 51, 49) == 2 && CPRules.Medal(30, 90, 34, 51, 50) == 3, "Damaged parcel caps the medal at silver");
            Check(CPRules.LandingDamage(15.9f, 16) == 0 && CPRules.LandingDamage(100, 16) == 35, "Landing damage");
            Check(CPRules.Rating(100, 50, 90) == 5 && CPRules.Rating(30, 5, 90) == 1, "Customer rating");
            Check(CPRules.VehicleDamage > CPRules.FallDamage && CPRules.PedestrianDamage < CPRules.ObstacleDamage, "Damage order: car > fall > obstacle > pedestrian");
        }

        static void Check(bool condition, string message) { checks++; if (!condition) throw new InvalidOperationException(message); }
    }
}
