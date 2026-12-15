using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Builds a development APK so Gradle compiles the framework's Android plugins (Java + manifest merge).
/// Usage: Unity -batchmode -quit -projectPath Unity/DemoProject -buildTarget Android -executeMethod AndroidBuildCheck.Build -apkPath /tmp/demo.apk
/// </summary>
public static class AndroidBuildCheck
{
    public static void Build()
    {
        var args = System.Environment.GetCommandLineArgs();
        string apk = Path.Combine(Path.GetTempPath(), "studio-demo.apk");
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-apkPath") apk = args[i + 1];

        const string scenePath = "Assets/Scenes/Boot.unity";
        if (!File.Exists(scenePath))
        {
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, scenePath);
        }

        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.baniantreee.studio.demo");
        var options = new BuildPlayerOptions
        {
            scenes = new[] { scenePath },
            target = BuildTarget.Android,
            locationPathName = apk,
            options = BuildOptions.Development,
        };
        EditorUserBuildSettings.buildAppBundle = false;
        var report = BuildPipeline.BuildPlayer(options);
        Debug.Log($"AndroidBuildCheck: {report.summary.result} errors={report.summary.totalErrors} size={report.summary.totalSize} path={apk}");
        if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
