using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Afterburn.Build.Editor
{
    /// <summary>
    /// Builds the game for Android phones. From the menu, or from a terminal:
    /// Unity -batchmode -quit -projectPath game -executeMethod Afterburn.Build.Editor.AndroidBuild.Apk
    /// </summary>
    public static class AndroidBuild
    {
        public const string ApkPath = "Builds/Afterburn.apk";

        [MenuItem("Afterburn/Build Android APK")]
        public static void Apk()
        {
            Configure();
            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = ApkPath,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            });
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"Android build failed: {report.summary.result}");
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
                return;
            }
            Debug.Log($"Android build done: {ApkPath} ({report.summary.totalSize / (1024 * 1024)} MB)");
        }

        /// <summary>The settings a phone needs, kept in code so that a desktop build is never touched by hand.</summary>
        public static void Configure()
        {
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.Android.startInFullscreen = true;
            PlayerSettings.Android.optimizedFramePacing = true;
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.Vulkan, UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.Afterburn.Afterburn");
            QualitySettings.vSyncCount = 0;
        }
    }
}
