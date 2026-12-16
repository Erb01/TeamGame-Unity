using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class DDShotsEditor
{
    // Called with -executeMethod DDShotsEditor.Run; the out folder is passed after -ddout.
    public static void Run()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        string outDir = "dd_shots";
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-ddout") outDir = args[i + 1];
        File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "../dd_shots.flag")), outDir);
        EditorSceneManager.OpenScene("Assets/DeliveryDash/Scenes/CityRooftops.unity");
        EditorApplication.EnterPlaymode();
    }
}
