using System.IO;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEngine;

/// <summary>
/// Compiles player scripts (UNITY_EDITOR undefined) for a device target, so platform-only branches such as
/// "#elif UNITY_ANDROID" are type-checked without a full build.
/// Usage: Unity -batchmode -quit -projectPath Unity/DemoProject -buildTarget Android -executeMethod PlayerCompileCheck.Android
/// </summary>
public static class PlayerCompileCheck
{
    public static void Android() => Run(BuildTarget.Android, BuildTargetGroup.Android);
    public static void iOS() => Run(BuildTarget.iOS, BuildTargetGroup.iOS);

    private static void Run(BuildTarget target, BuildTargetGroup group)
    {
        var output = Path.Combine(Path.GetTempPath(), "studio-player-compile-" + target);
        var settings = new ScriptCompilationSettings { target = target, group = group, options = ScriptCompilationOptions.None };
        var result = PlayerBuildInterface.CompilePlayerScripts(settings, output);
        bool ok = result.assemblies != null && result.assemblies.Contains("Studio.Framework.Platform.dll");
        Debug.Log($"PlayerCompileCheck {target}: {(ok ? "OK" : "FAILED")} ({result.assemblies?.Count ?? 0} assemblies)");
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }
}
