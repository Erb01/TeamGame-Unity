#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeliveryDash
{
    // Dev only: renders review shots of every map into a folder, then closes the editor.
    public sealed class DDShots : MonoBehaviour
    {
        static readonly string[] Maps = { "CityRooftops", "IndustrialExpress", "SkylineRush", "NightDelivery" };
        static string flag, outDir;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            flag = Path.GetFullPath(Path.Combine(Application.dataPath, "../dd_shots.flag"));
            if (!File.Exists(flag) || FindObjectOfType<DDShots>() != null) return;
            outDir = File.ReadAllText(flag).Trim();
            Directory.CreateDirectory(outDir);
            GameObject go = new GameObject("DDShots");
            DontDestroyOnLoad(go);
            go.AddComponent<DDShots>();
        }

        Camera cam;
        RenderTexture rt;
        Texture2D tex;

        IEnumerator Start()
        {
            cam = new GameObject("ShotCam").AddComponent<Camera>();
            DontDestroyOnLoad(cam.gameObject);
            cam.enabled = false;
            cam.fieldOfView = 70f;
            cam.farClipPlane = 2500f;
            rt = new RenderTexture(1280, 720, 24);
            tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            int oldDifficulty = (int)DDSettings.Difficulty;
            if (outDir.Contains("hard")) DDSettings.Difficulty = DDDifficulty.Hard;
            string only = Path.GetFileName(outDir).StartsWith("only_") ? Path.GetFileName(outDir).Substring(5) : null;

            for (int m = 0; m < Maps.Length; m++)
            {
                if (only != null && only != Maps[m]) continue;
                SceneManager.LoadScene(Maps[m]);
                for (int i = 0; i < 40; i++) yield return null;
                Shoot(Maps[m]);
                yield return null;
            }
            DDSettings.Difficulty = (DDDifficulty)oldDifficulty;
            File.Delete(flag);
            UnityEditor.EditorApplication.Exit(0);
        }

        void Shoot(string map)
        {
            cam.clearFlags = CameraClearFlags.Skybox;
            List<BoxCollider> roofs = new List<BoxCollider>();
            foreach (BoxCollider b in FindObjectsByType<BoxCollider>(FindObjectsSortMode.None))
                if (b.name.StartsWith("Roof ") && b.name.Contains("safe landing")) roofs.Add(b);
            roofs.Sort((a, b) => a.bounds.center.z.CompareTo(b.bounds.center.z));
            File.WriteAllText(Path.Combine(outDir, map + "_log.txt"), "roofs " + roofs.Count);

            int n = 0;
            for (int i = 0; i < roofs.Count - 1; i += Mathf.Max(1, roofs.Count / 9))
            {
                Vector3 a = Top(roofs[i]), b = Top(roofs[Mathf.Min(i + 1, roofs.Count - 1)]);
                Vector3 dir = (b - a); dir.y = 0f; dir.Normalize();
                Save(map + "_eye_" + (n++).ToString("00"), a - dir * 7f + Vector3.up * 3f, b + Vector3.up * 1f);
            }
            for (int s = 0; s < 4; s++)
            {
                Vector3 c = Top(roofs[Mathf.Min(roofs.Count - 1, s * roofs.Count / 4 + roofs.Count / 8)]);
                Save(map + "_side_" + s, c + new Vector3(-75f, 45f, -20f), c + new Vector3(0f, 0f, 30f));
            }
            Vector3 mid = Top(roofs[roofs.Count / 3]);
            Save(map + "_high", mid + new Vector3(0f, 140f, -150f), mid + new Vector3(0f, 0f, 60f));

            Extra(map);
            Transform challenges = GameObject.Find("DD_CourseChallenges") != null ? GameObject.Find("DD_CourseChallenges").transform : null;
            if (challenges != null)
            {
                int k = 0;
                foreach (Transform ch in challenges)
                {
                    if (k >= 8) break;
                    Vector3 p = ch.position;
                    Save(map + "_hz_" + (k++).ToString("00") + "_" + ch.name.Replace(" ", ""), p + new Vector3(0f, 7f, -13f), p + Vector3.up * 1f);
                }
            }
        }

        void Extra(string map)
        {
            int k = 0;
            foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (t.name == "Lift glass tube")
                {
                    Bounds b = new Bounds(t.GetChild(0).position, Vector3.zero);
                    foreach (Renderer r in t.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                    Vector3 c = new Vector3(b.center.x, b.max.y - 3.4f, b.center.z);
                    Save(map + "_lift_" + k + "_side", c + new Vector3(-24f, 10f, -6f), c);
                    Save(map + "_lift_" + k + "_eye", new Vector3(c.x, c.y + 2f, b.min.z - 6f), new Vector3(c.x, c.y, b.max.z));
                    Save(map + "_lift_" + k + "_low", c + new Vector3(-14f, -14f, 0f), c);
                    k++;
                }
                if (t.name == "Trap pit")
                {
                    Save(map + "_trap_" + (k++), t.position + new Vector3(0f, 12f, 6f), t.position + new Vector3(0f, 2f, -3f));
                    Save(map + "_trap_" + (k++), t.position + new Vector3(-9f, 9f, -10f), t.position + Vector3.up * 2.5f);
                }
                if (t.name == "DD_DeliveryStation")
                {
                    Vector3 d = FindObjectOfType<DDRun>().delivery.position;
                    Save(map + "_station_front", d + new Vector3(0f, 3f, -12f), d + new Vector3(0f, 2f, 3f));
                    Save(map + "_station_side", d + new Vector3(14f, 9f, -8f), d + new Vector3(0f, 1f, 1f));
                }
            }
            foreach (DDObstacle o in FindObjectsByType<DDObstacle>(FindObjectsSortMode.None))
                if (o.kind == DDObstacleKind.Conveyor)
                    Save(map + "_conveyor_" + (k++), o.transform.position + new Vector3(-6f, 6f, -10f), o.transform.position);

            // The four couriers next to each other, then one of them running.
            DDRun run = FindObjectOfType<DDRun>();
            if (run == null || map != "CityRooftops") return;
            int old = DDSettings.Character;
            Vector3 basePos = run.spawn.position + new Vector3(0f, 0f, 6f);
            List<GameObject> made = new List<GameObject>();
            for (int i = 0; i < 4; i++)
            {
                DDSettings.Character = i;
                GameObject g = new GameObject("Shot courier " + i);
                g.transform.position = basePos + new Vector3((i - 1.5f) * 1.3f, 0f, 0f);
                g.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                DDCourierAvatar av = g.AddComponent<DDCourierAvatar>();
                av.Build(g.transform);
                av.SnapFacing(180f);
                for (int f = 0; f < 5; f++) av.UpdateAvatar(Vector3.back, i == 3 ? 9f : 0f, true, false, true, 0.13f);
                made.Add(g);
            }
            DDSettings.Character = old;
            Save(map + "_couriers", basePos + new Vector3(0f, 1.3f, -4.2f), basePos + Vector3.up * 0.95f);
            Save(map + "_couriers_back", basePos + new Vector3(2f, 2f, 4.5f), basePos + Vector3.up * 0.95f);
            foreach (GameObject g in made) DestroyImmediate(g);
        }

        static Vector3 Top(BoxCollider b) { return new Vector3(b.bounds.center.x, b.bounds.max.y, b.bounds.center.z); }

        void Save(string name, Vector3 from, Vector3 at)
        {
            cam.transform.position = from;
            cam.transform.LookAt(at);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(outDir, name + ".jpg"), tex.EncodeToJPG(80));
        }
    }
}
#endif
