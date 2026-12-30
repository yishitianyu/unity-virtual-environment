using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.XR.OpenXR;

public static class CafeWindowsBuild
{
    [MenuItem("CozyCafe/Build Windows/Desktop and OpenXR")]
    public static void Desktop() => Build(false);

    [MenuItem("CozyCafe/Build Windows/Quest Link VR only")]
    public static void QuestLink() => Build(true);

    static void Build(bool vrOnly)
    {
        var settings = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
        if (!settings || !settings.InitManagerOnStart || !settings.Manager.activeLoaders.Any(loader => loader is OpenXRLoader))
            throw new InvalidOperationException("Enable OpenXR on startup for Windows.");

        var name = vrOnly ? "CozyCafeVR" : "CozyCafe";
        var previousMode = PlayerSettings.fullScreenMode;
        var previousResize = PlayerSettings.resizableWindow;
        try
        {
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { "Assets/Scenes/MainScene.unity" },
                target = BuildTarget.StandaloneWindows64,
                locationPathName = $"Builds/{name}/{name}.exe",
                extraScriptingDefines = vrOnly ? new[] { "CAFE_VR_ONLY" } : Array.Empty<string>()
            });
            Debug.Log($"{name} build {report.summary.result}, errors {report.summary.totalErrors}");
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("Windows build failed");
        }
        finally
        {
            PlayerSettings.fullScreenMode = previousMode;
            PlayerSettings.resizableWindow = previousResize;
        }
    }
}
