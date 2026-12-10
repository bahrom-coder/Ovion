using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Ovion.Editor
{
    /// <summary>
    /// Player builds. From the editor: OVION ▸ Build ▸ Windows (x64). From the command line:
    ///   Unity -batchmode -quit -projectPath . -executeMethod Ovion.Editor.BuildScript.BuildWindows
    /// Windows builds need the "Windows Build Support (Mono)" module installed in Unity Hub,
    /// Android builds the "Android Build Support" module (with OpenJDK and Android SDK/NDK).
    /// </summary>
    public static class BuildScript
    {
        [MenuItem("OVION/Build/Windows (x64)", priority = 40)]
        public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, "Builds/Windows/OVION.exe");

        [MenuItem("OVION/Build/Linux (x64)", priority = 41)]
        public static void BuildLinux() => Build(BuildTarget.StandaloneLinux64, "Builds/Linux/OVION.x86_64");

        [MenuItem("OVION/Build/Android (APK)", priority = 42)]
        public static void BuildAndroid()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                Debug.LogError("[OVION] Android Build Support is not installed. Add it to this editor in Unity Hub (Installs ▸ Add modules), then try again.");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            SetAndroidToolPaths();
            ConfigureMobilePlayer();
            Build(BuildTarget.Android, "Builds/Android/OVION.apk");
        }

        private static void SetAndroidToolPaths()
        {
            var editorRoot = Path.GetDirectoryName(EditorApplication.applicationPath);
            var androidPlayer = Path.Combine(editorRoot, "Data", "PlaybackEngines", "AndroidPlayer");
            var sdkPath = Path.Combine(androidPlayer, "SDK");
            var ndkPath = Path.Combine(androidPlayer, "NDK");
            var jdkPath = Path.Combine(androidPlayer, "OpenJDK");

            // Unity 2019.3+ official API for setting Android tool paths
            if (Directory.Exists(sdkPath))
            {
                UnityEditor.Android.AndroidExternalToolsSettings.sdkRootPath = sdkPath;
                Debug.Log($"[OVION] SDK: {sdkPath}");
            }
            if (Directory.Exists(ndkPath))
            {
                UnityEditor.Android.AndroidExternalToolsSettings.ndkRootPath = ndkPath;
                Debug.Log($"[OVION] NDK: {ndkPath}");
            }
            if (Directory.Exists(jdkPath))
            {
                UnityEditor.Android.AndroidExternalToolsSettings.jdkRootPath = jdkPath;
                Debug.Log($"[OVION] JDK: {jdkPath}");
            }
        }

        /// <summary>Landscape-only, 64-bit ARM, IL2CPP: what Google Play requires and what the touch layout expects.</summary>
        public static void ConfigureMobilePlayer()
        {
            var android = UnityEditor.Build.NamedBuildTarget.Android;
            if (string.IsNullOrEmpty(PlayerSettings.GetApplicationIdentifier(android)) ||
                PlayerSettings.GetApplicationIdentifier(android) == "com.DefaultCompany.OVION")
                PlayerSettings.SetApplicationIdentifier(android, "com.ovionteam.ovion");
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        }

        private static void Build(BuildTarget target, string output)
        {
            ProjectSetup.Setup();
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) scenes = new[] { "Assets/OVION/Scenes/OVION_Main.unity" };
            Directory.CreateDirectory(Path.GetDirectoryName(output) ?? "Builds");
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = output,
                target = target,
                targetGroup = BuildPipeline.GetBuildTargetGroup(target),
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
                Debug.Log($"[OVION] Build succeeded: {output} ({summary.totalSize / (1024 * 1024)} MB)");
            else
                Debug.LogError($"[OVION] Build failed: {summary.result}, {summary.totalErrors} errors");
            if (Application.isBatchMode) EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
