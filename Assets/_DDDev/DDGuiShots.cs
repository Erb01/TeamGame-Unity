using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DeliveryDash
{
    // Dev only (removed before the real build): with -ddshots <folder> the player saves screenshots
    // of the menu pages, the briefing, the HUD and the ghost, then quits. Old settings are put back.
    public sealed class DDGuiShots : MonoBehaviour
    {
        static string outDir;
        static int width = 1280, height = 720;
        const string FullKey = "DeliveryDash.v7.Settings.Fullscreen", BriefKey = "DeliveryDash.v7.Settings.Briefing";
        static int oldFull, oldBrief;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-ddshots") outDir = args[i + 1];
                if (args[i] == "-ddw") width = int.Parse(args[i + 1]);
                if (args[i] == "-ddh") height = int.Parse(args[i + 1]);
            }
            if (outDir == null) return;
            Directory.CreateDirectory(outDir);
            oldFull = PlayerPrefs.GetInt(FullKey, 1); oldBrief = PlayerPrefs.GetInt(BriefKey, 1);
            PlayerPrefs.SetInt(FullKey, 0); PlayerPrefs.SetInt(BriefKey, 1);
            GameObject go = new GameObject("DDGuiShots");
            DontDestroyOnLoad(go);
            go.AddComponent<DDGuiShots>();
        }

        static void SetField(object target, string name, object value)
        {
            target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);
        }

        IEnumerator Start()
        {
            Screen.SetResolution(width, height, false);
            string tag = width + "x" + height + "_";
            yield return Wait(90);
            Screen.SetResolution(width, height, false);
            yield return Wait(10);
            yield return Shot(tag + "menu");

            DDHud hud = FindFirstObjectByType<DDHud>();
            if (hud != null)
            {
                SetField(hud, "settings", true);
                yield return Wait(5);
                yield return Shot(tag + "settings");
                SetField(hud, "settings", false);
                SetField(hud, "controls", true);
                yield return Wait(5);
                yield return Shot(tag + "controls");
                SetField(hud, "waiting", 2);
                yield return Wait(3);
                yield return Shot(tag + "controls_waiting");
                SetField(hud, "waiting", -1);
                SetField(hud, "controls", false);
                SetField(hud, "characters", true);
                yield return Wait(20);
                yield return Shot(tag + "couriers");
                SetField(hud, "characters", false);
            }

            SceneManager.LoadScene("CityRooftops");
            yield return Wait(120);
            yield return Shot(tag + "briefing");
            DDRun run = FindFirstObjectByType<DDRun>();
            if (run == null) { Application.Quit(); yield break; }
            run.CloseBriefing();
            yield return Wait(40);
            yield return Shot(tag + "hud");

            // Ghost check: a fake best run (straight line next to the courier) is saved, the map is reloaded,
            // the ghost must appear. If a real best run exists it is kept and shown instead.
            string ghostFile = DDGhost.FilePath(run.Map.id, run.Difficulty);
            bool hadGhost = File.Exists(ghostFile);
            if (!hadGhost)
            {
                Transform t = run.motor.transform;
                DDGhostData fake = new DDGhostData { time = 10f };
                for (int i = 0; i < 100; i++) { fake.points.Add(t.position + t.right * 1.2f + t.forward * (2f + i * 0.05f)); fake.yaw.Add(t.eulerAngles.y); }
                File.WriteAllText(ghostFile, JsonUtility.ToJson(fake));
            }
            SceneManager.LoadScene("CityRooftops");
            yield return Wait(120);
            run = FindFirstObjectByType<DDRun>();
            if (run != null) run.CloseBriefing();
            yield return Wait(45);
            yield return Shot(tag + "ghost");
            if (!hadGhost) File.Delete(ghostFile);
            PlayerPrefs.SetInt(FullKey, oldFull); PlayerPrefs.SetInt(BriefKey, oldBrief); PlayerPrefs.Save();
            Application.Quit();
        }

        static IEnumerator Wait(int frames) { for (int i = 0; i < frames; i++) yield return null; }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(outDir, name + ".jpg"), tex.EncodeToJPG(85));
            Destroy(tex);
        }
    }
}
