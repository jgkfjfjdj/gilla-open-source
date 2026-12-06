// Editor-only: builds the Quest APK (not part of the game).
// Menu: Dreaful > Build Quest APK. Or from the command line: -executeMethod DreafulBuild.Apk
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class DreafulBuild
{
    public const string DefaultOutput = "D:/DreafulUnity/Build/DreafulApes.apk";

    // the build server (GitHub Actions) sets DREAFUL_APK_OUT to put the APK somewhere else
    public static string Output
    {
        get
        {
            string env = System.Environment.GetEnvironmentVariable("DREAFUL_APK_OUT");
            return string.IsNullOrEmpty(env) ? DefaultOutput : env;
        }
    }

    [MenuItem("Dreaful/Build Quest APK")]
    public static void Apk()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Output));
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
        {
            Debug.Log("[DreafulBuild] switching the project to Android (the first time re-imports assets and takes a while)");
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        }
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.dreafulapes.game");
        PlayerSettings.productName = "DreafulApes";
        EditorUserBuildSettings.buildAppBundle = false;
        DreafulXRSetup.Android();
        DreafulLightmapSetup.Apply();

        var options = new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = Output,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.None,
        };
        Debug.Log("[DreafulBuild] building " + string.Join(", ", options.scenes) + " -> " + Output);
        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary s = report.summary;
        Debug.Log("[DreafulBuild] result=" + s.result + " errors=" + s.totalErrors + " warnings=" + s.totalWarnings
            + " size=" + (s.totalSize / (1024 * 1024)) + "MB time=" + s.totalTime);
        if (s.result != BuildResult.Succeeded)
        {
            foreach (var step in report.steps)
                foreach (var m in step.messages)
                    if (m.type == LogType.Error || m.type == LogType.Exception)
                        Debug.LogError("[DreafulBuild] " + step.name + ": " + m.content);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
        else if (!Application.isBatchMode)
        {
            EditorUtility.RevealInFinder(Output);
        }
    }
}
