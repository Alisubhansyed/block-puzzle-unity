using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Command-line build entry point used by GitHub Actions (GameCI):
///   -executeMethod BuildScript.BuildAndroid
/// Also available in the editor menu: Build > Android APK.
/// </summary>
public static class BuildScript
{
    const string ScenePath = "Assets/Scenes/Main.unity";
    const string OutputPath = "build/Android/BlockPuzzle.apk";

    // Change this before your first Play Store release: it can never change afterwards.
    const string AppId = "com.blockpuzzle.game";

    [MenuItem("Build/Android APK")]
    public static void BuildAndroid()
    {
        EnsureScene();
        ConfigurePlayer();

        Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
        EditorUserBuildSettings.buildAppBundle = false;

        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = OutputPath,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.None,
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        Debug.Log($"[BuildScript] Result: {report.summary.result}, size: {report.summary.totalSize} bytes, " +
                  $"errors: {report.summary.totalErrors}");

        if (Application.isBatchMode)
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    static void EnsureScene()
    {
        if (!File.Exists(ScenePath))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
        }
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
    }

    static void ConfigurePlayer()
    {
        var android = NamedBuildTarget.Android;

        PlayerSettings.companyName = "Indie Studio";
        PlayerSettings.productName = "Block Puzzle";
        PlayerSettings.SetApplicationIdentifier(android, AppId);
        PlayerSettings.bundleVersion = "0.1." + RunNumber();
        PlayerSettings.Android.bundleVersionCode = RunNumber();

        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;

        // Google Play requires 64-bit builds, which need IL2CPP on ARM64.
        PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
    }

    static int RunNumber()
    {
        // GameCI passes "-androidVersionCode <n>" on the command line.
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-androidVersionCode" && int.TryParse(args[i + 1], out int code) && code > 0)
                return code;

        string run = Environment.GetEnvironmentVariable("GITHUB_RUN_NUMBER");
        return int.TryParse(run, out int n) ? n : 1;
    }
}
