using System.Linq;
using UnityEditor;
using UnityEngine;

public static class DDDevBuild
{
    // -executeMethod DDDevBuild.Build -ddbuild <path to exe>
    public static void Build()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        string path = null;
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-ddbuild") path = args[i + 1];
        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes, locationPathName = path, target = BuildTarget.StandaloneWindows64, options = BuildOptions.None });
        Debug.Log("DD BUILD RESULT: " + report.summary.result + " errors " + report.summary.totalErrors);
        EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }
}
