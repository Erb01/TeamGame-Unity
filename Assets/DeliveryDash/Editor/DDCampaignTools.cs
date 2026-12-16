using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeliveryDash.Editor
{
    public static class DDCampaignTools
    {
        const string Root = "Assets/DeliveryDash/";
        static readonly string[] Scenes = { "DeliveryDashMenu", "CityRooftops", "IndustrialExpress", "SkylineRush", "NightDelivery" };
        static string ScenePath(string name) { return Root + "Scenes/" + name + ".unity"; }

        [MenuItem("Tools/Delivery Dash/1 - Configure campaign scenes")]
        public static void Configure()
        {
            var campaign = Scenes.Select(n => new EditorBuildSettingsScene(ScenePath(n), true)).ToList();
            foreach (var old in EditorBuildSettings.scenes)
                if (!campaign.Any(s => s.path == old.path)) campaign.Add(old);
            foreach (string name in Scenes)
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath(name)) == null)
                    throw new InvalidOperationException("Missing scene: " + ScenePath(name));
            EditorBuildSettings.scenes = campaign.ToArray();
            Debug.Log("Delivery Dash: five campaign scenes configured. Open the main menu and press Play.");
        }

        [MenuItem("Tools/Delivery Dash/2 - Open main menu")]
        public static void OpenMenu()
        {
            if (EditorApplication.isPlaying) return;
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath(Scenes[0]));
        }

        [MenuItem("Tools/Delivery Dash/3 - Validate imported campaign")]
        public static void ValidateCampaign()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("Stop Play Mode before validating the imported assets.");
                return;
            }
            var errors = new List<string>();
            int objects = 0;
            DDCampaign config = AssetDatabase.LoadAssetAtPath<DDCampaign>(Root + "Config/AlmatyCampaign.asset");
            Check(config != null, "Campaign asset missing", errors);
            if (config != null)
            {
                Check(config.maps != null && config.maps.Length == 4, "Expected four maps", errors);
                Check(config.difficulties != null && config.difficulties.Length == 3, "Expected three difficulties", errors);
                if (config.difficulties != null)
                    foreach (var profile in config.difficulties)
                        Check(profile.checkpoints, "All campaign difficulties should allow checkpoint recovery", errors);
                if (config.maps != null)
                    foreach (var map in config.maps)
                    {
                        Check(map != null && !string.IsNullOrEmpty(map.id), "Map identity missing", errors);
                        if (map == null) continue;
                        Check(map.targets != null && map.targets.Length == 3, map.title + ": difficulty targets missing", errors);
                        if (map.targets == null) continue;
                        for (int d = 0; d < map.targets.Length; d++)
                        {
                            DDTargets t = map.targets[d];
                            Check(t != null && t.gold > 0 && t.silver > t.gold && t.bronze > t.silver, map.title + ": invalid medal order", errors);
                            if (t != null) Check(t.deadline > t.bronze, map.title + ": invalid deadline", errors);
                        }
                    }
            }
            foreach (string name in Scenes)
            {
                Scene scene = default(Scene);
                try
                {
                    scene = EditorSceneManager.OpenPreviewScene(ScenePath(name));
                    GameObject[] roots = scene.GetRootGameObjects();
                    var transforms = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
                    objects += transforms.Length;
                    foreach (Transform t in transforms)
                    {
                        if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0) errors.Add(name + ": missing script on " + t.name);
                        foreach (Renderer renderer in t.GetComponents<Renderer>())
                            foreach (Material material in renderer.sharedMaterials)
                                Check(material != null && material.shader != null, name + ": missing material/shader on " + t.name, errors);
                    }
                    var runs = roots.SelectMany(r => r.GetComponentsInChildren<DDRun>(true)).ToArray();
                    Check(runs.Length == 1, name + ": exactly one DDRun required", errors);
                    if (runs.Length != 1) continue;
                    DDRun run = runs[0];
                    Check(run.campaign == config, name + ": campaign reference", errors);
                    Check(roots.SelectMany(r => r.GetComponentsInChildren<AudioListener>(true)).Count() == 1, name + ": audio listener count", errors);
                    if (name == Scenes[0])
                    {
                        Check(run.menuOnly, "Menu scene flag", errors);
                        continue;
                    }
                    Check(!run.menuOnly && run.motor != null, name + ": motor reference", errors);
                    Check(run.spawn != null && run.pickup != null && run.delivery != null && run.startGate != null, name + ": run targets missing", errors);
                    Check(run.checkpoints != null && run.checkpoints.Length == 4 && run.checkpoints.All(p => p != null), name + ": checkpoint references", errors);
                    if (run.motor != null)
                    {
                        Check(run.motor.view != null && run.motor.view.motor == run.motor && run.motor.view.run == run, name + ": camera binding", errors);
                        Check(run.motor.GetComponent<CharacterController>() != null, name + ": controller missing", errors);
                    }
                    var checkpoints = roots.SelectMany(r => r.GetComponentsInChildren<DDCheckpoint>(true)).OrderBy(c => c.index).ToArray();
                    Check(checkpoints.Length == 4, name + ": checkpoint triggers missing", errors);
                    var floors = transforms.Select(t => t.GetComponent<BoxCollider>()).Where(c => c != null && c.name.StartsWith("Roof ") && c.name.Contains("safe landing")).ToArray();
                    for (int i = 0; i < checkpoints.Length; i++)
                    {
                        Check(checkpoints[i].index == i && checkpoints[i].run == run, name + ": checkpoint order", errors);
                        BoxCollider area = checkpoints[i].GetComponent<BoxCollider>();
                        Check(area != null && area.enabled && area.isTrigger && area.size.x >= 16 && area.size.y >= 24, name + ": checkpoint needs full-width airborne trigger", errors);
                        if (i < run.checkpoints.Length && run.checkpoints[i] != null)
                        {
                            Vector3 pos = run.checkpoints[i].position;
                            Check(floors.Any(f => Mathf.Abs(f.bounds.max.y - pos.y) < .3f && Mathf.Abs(f.bounds.center.x - pos.x) < f.bounds.extents.x - .5f && Mathf.Abs(f.bounds.center.z - pos.z) < f.bounds.extents.z - .5f), name + ": recovery point has no safe roof", errors);
                        }
                    }
                    foreach (Transform t in transforms)
                    {
                        if (t.name.StartsWith("SIGN / CHECKPOINT")) Check(!t.gameObject.activeSelf, name + ": obstructing checkpoint text still active", errors);
                        if (t.name == "Low parkour barrier" && t.gameObject.activeInHierarchy)
                            Check(t.localScale.x >= 15.5f, name + ": hurdle leaves a walking bypass", errors);
                    }
                    foreach (DDObstacle obstacle in roots.SelectMany(r => r.GetComponentsInChildren<DDObstacle>(true)))
                    {
                        if (!obstacle.name.Contains(" / section ")) continue;
                        Vector3 pos = obstacle.transform.position;
                        Check(floors.Any(f => Mathf.Abs(f.bounds.max.y - pos.y) < .3f && Mathf.Abs(f.bounds.center.x - pos.x) < .1f && Mathf.Abs(f.bounds.center.z - pos.z) < .1f), name + ": obstacle off its roof centre: " + obstacle.name, errors);
                        if (obstacle.kind == DDObstacleKind.LaserGate || obstacle.kind == DDObstacleKind.Press)
                            Check(obstacle.zone != null && obstacle.zone.bounds.size.x >= 15.5f, name + ": machine does not cover lane", errors);
                        if (obstacle.kind == DDObstacleKind.Conveyor)
                            Check(obstacle.solid != null && obstacle.solid.bounds.size.x >= 15.5f, name + ": conveyor does not cover lane", errors);
                    }
                }
                catch (Exception ex)
                {
                    errors.Add(name + ": " + ex.Message);
                }
                finally
                {
                    if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
                }
            }
            foreach (DDObstacleKind kind in Enum.GetValues(typeof(DDObstacleKind)))
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/" + kind + ".prefab");
                Check(prefab != null, "Missing obstacle prefab: " + kind, errors);
                if (prefab == null) continue;
                DDObstacle obstacle = prefab.GetComponent<DDObstacle>();
                Check(obstacle != null && obstacle.kind == kind, "Wrong obstacle component: " + kind, errors);
                if (obstacle != null) Check(obstacle.solid != null || obstacle.zone != null, "Missing collider: " + kind, errors);
            }
            Shader sky = AssetDatabase.LoadAssetAtPath<Shader>(Root + "Resources/AlmatySky.shader");
            Check(sky != null && !ShaderUtil.ShaderHasError(sky), "AlmatySky shader import error", errors);
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(Root + "Materials/CourierLit.shader");
            Check(shader != null && !ShaderUtil.ShaderHasError(shader), "CourierLit shader import error", errors);
            try
            {
                DDRuleChecks.Run();
            }
            catch (Exception ex)
            {
                errors.Add("Rule checks: " + ex.Message);
            }
            foreach (string name in Scenes)
                Check(EditorBuildSettings.scenes.Any(s => s.enabled && s.path == ScenePath(name)), "Scene missing from build list: " + name, errors);
            string report = "Delivery Dash Unity validation / " + DateTime.UtcNow.ToString("O") + "\nUnity " + Application.unityVersion +
                "\nObjects inspected: " + objects + "\nErrors: " + errors.Count + "\n" + string.Join("\n", errors.ToArray()) +
                "\nThis validates imports, references and rules. A manual Play Mode pass is still required.\n";
            Directory.CreateDirectory("Temp");
            File.WriteAllText("Temp/DeliveryDash_Validation.txt", report);
            if (errors.Count > 0) Debug.LogError(report);
            else Debug.Log(report);
        }

        [MenuItem("Tools/Delivery Dash/4 - Build Windows PC (.exe)")]
        public static void BuildWindowsPC()
        {
            Configure();
            string path = EditorUtility.SaveFilePanel("Build Delivery Dash (Windows PC)", "Builds", "DeliveryDash_Almaty", "exe");
            if (string.IsNullOrEmpty(path)) return;
            string[] scenes = Scenes.Select(ScenePath).ToArray();
            var options = new BuildPlayerOptions {
                scenes = scenes,
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log("Delivery Dash PC Build finished: " + report.summary.result + " (" + path + ")");
        }

        static void Check(bool value, string message, List<string> errors)
        {
            if (!value) errors.Add(message);
        }
    }
}
