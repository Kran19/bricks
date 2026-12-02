using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AmazingBricks.Editor
{
    public static class AmazingBricksBuildPipeline
    {
        private static readonly string[] BuildScenes = { "Assets/Scenes/AmazingBricks.unity" };

        [MenuItem("Amazing Bricks/Build/Android APK (Playable)")]
        public static void BuildAndroidPlayableApk()
        {
            EnsureScenePrepared();
            AmazingBricksProjectSetup.ConfigureMobilePlayerSettings();

            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.development = false;

            string outputDir = Path.GetFullPath("Builds/Android");
            Directory.CreateDirectory(outputDir);
            string outputPath = Path.Combine(outputDir, "AmazingBricks.apk");

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = BuildScenes,
                locationPathName = outputPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            ExecuteBuild(options, "Android Playable APK");
        }

        [MenuItem("Amazing Bricks/Build/Android Development APK")]
        public static void BuildAndroidDevApk()
        {
            EnsureScenePrepared();
            AmazingBricksProjectSetup.ConfigureMobilePlayerSettings();

            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.development = true;

            string outputDir = Path.GetFullPath("Builds/Android");
            Directory.CreateDirectory(outputDir);
            string outputPath = Path.Combine(outputDir, "AmazingBricks-Dev.apk");

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = BuildScenes,
                locationPathName = outputPath,
                target = BuildTarget.Android,
                options = BuildOptions.Development
            };

            ExecuteBuild(options, "Android Development APK");
        }

        [MenuItem("Amazing Bricks/Build/Android Release AAB")]
        public static void BuildAndroidReleaseAab()
        {
            EnsureScenePrepared();
            AmazingBricksProjectSetup.ConfigureMobilePlayerSettings();

            EditorUserBuildSettings.buildAppBundle = true;
            EditorUserBuildSettings.development = false;

            string outputDir = Path.GetFullPath("Builds/Android");
            Directory.CreateDirectory(outputDir);
            string outputPath = Path.Combine(outputDir, "AmazingBricks-Release.aab");

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = BuildScenes,
                locationPathName = outputPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            ExecuteBuild(options, "Android Release AAB");
        }

        [MenuItem("Amazing Bricks/Build/iOS Xcode Project")]
        public static void BuildIOSXcodeProject()
        {
            EnsureScenePrepared();
            AmazingBricksProjectSetup.ConfigureMobilePlayerSettings();

            string outputPath = Path.GetFullPath("Builds/iOS/AmazingBricks-Xcode");
            Directory.CreateDirectory(outputPath);

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = BuildScenes,
                locationPathName = outputPath,
                target = BuildTarget.iOS,
                options = BuildOptions.None
            };

            ExecuteBuild(options, "iOS Xcode Project");
        }

        [MenuItem("Amazing Bricks/Build/WebGL (Chrome)")]
        public static void BuildWebGL()
        {
            EnsureScenePrepared();
            AmazingBricksProjectSetup.ConfigureMobilePlayerSettings();

            // Disable compression so any simple local static HTTP server (e.g. python -m http.server) runs cleanly in Chrome
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.defaultWebScreenWidth = 450;
            PlayerSettings.defaultWebScreenHeight = 800;

            string outputPath = Path.GetFullPath("Builds/WebGL");
            Directory.CreateDirectory(outputPath);

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = BuildScenes,
                locationPathName = outputPath,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };

            ExecuteBuild(options, "WebGL (Chrome)");
        }

        [MenuItem("Amazing Bricks/Build/Windows Profiling Player")]
        public static void BuildWindowsProfilingPlayer()
        {
            EnsureScenePrepared();
            AmazingBricksProjectSetup.ConfigureMobilePlayerSettings();

            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 540;
            PlayerSettings.defaultScreenHeight = 960;
            PlayerSettings.runInBackground = true;

            string outputDir = Path.GetFullPath("Builds/Performance/Player");
            Directory.CreateDirectory(outputDir);
            string outputPath = Path.Combine(outputDir, "AmazingBricks.exe");

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = BuildScenes,
                locationPathName = outputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            };

            ExecuteBuild(options, "Windows Profiling Player");
        }

        [MenuItem("Amazing Bricks/Build/Validate Mobile Build Configuration")]
        public static void ValidateMobileBuildConfiguration()
        {
            AmazingBricksProjectSetup.ConfigureMobilePlayerSettings();

            bool androidSupported = BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android);
            bool iosSupported = BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS);
            string androidId = PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android);
            string iosId = PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS);
            ScriptingImplementation androidBackend = PlayerSettings.GetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android);
            ScriptingImplementation iosBackend = PlayerSettings.GetScriptingBackend(UnityEditor.Build.NamedBuildTarget.iOS);

            PluginImporter iosPlugin = AssetImporter.GetAtPath("Assets/Plugins/iOS/AmazingBricksHaptics.mm") as PluginImporter;
            bool iosPluginValid = iosPlugin != null
                && !iosPlugin.GetCompatibleWithAnyPlatform()
                && !iosPlugin.GetCompatibleWithEditor()
                && iosPlugin.GetCompatibleWithPlatform(BuildTarget.iOS);

            bool ok = true;
            if (string.IsNullOrEmpty(androidId) || androidId != "com.amazingbricks.game") { Debug.LogError($"[BuildValidation] Invalid Android application id: {androidId}"); ok = false; }
            if (string.IsNullOrEmpty(iosId) || iosId != "com.amazingbricks.game") { Debug.LogError($"[BuildValidation] Invalid iOS bundle id: {iosId}"); ok = false; }
            if (androidBackend != ScriptingImplementation.IL2CPP) { Debug.LogError($"[BuildValidation] Android scripting backend is {androidBackend}, expected IL2CPP."); ok = false; }
            if (iosBackend != ScriptingImplementation.IL2CPP) { Debug.LogError($"[BuildValidation] iOS scripting backend is {iosBackend}, expected IL2CPP."); ok = false; }
            if ((int)PlayerSettings.Android.minSdkVersion < 25) { Debug.LogError($"[BuildValidation] Android minSdkVersion is {(int)PlayerSettings.Android.minSdkVersion}, expected >= 25."); ok = false; }
            if ((PlayerSettings.Android.targetArchitectures & AndroidArchitecture.ARM64) == 0) { Debug.LogError("[BuildValidation] Android ARM64 architecture must be enabled."); ok = false; }
            if (PlayerSettings.defaultInterfaceOrientation != UIOrientation.Portrait) { Debug.LogError("[BuildValidation] Default orientation must be Portrait."); ok = false; }
            if (PlayerSettings.iOS.targetOSVersionString != "13.0") { Debug.LogError($"[BuildValidation] iOS target OS is {PlayerSettings.iOS.targetOSVersionString}, expected 13.0."); ok = false; }
            if (!iosPluginValid) { Debug.LogError("[BuildValidation] AmazingBricksHaptics.mm must be configured as iOS-only."); ok = false; }
            if (!File.Exists(Path.GetFullPath(BuildScenes[0]))) { Debug.LogError("[BuildValidation] Main scene missing."); ok = false; }

            string summary = $"[BuildValidation] configValid={ok} | androidModuleInstalled={androidSupported} | iosModuleInstalled={iosSupported} | " +
                             $"androidId={androidId} | minSdk={(int)PlayerSettings.Android.minSdkVersion} | arch={PlayerSettings.Android.targetArchitectures} | " +
                             $"iosId={iosId} | iosMinOS={PlayerSettings.iOS.targetOSVersionString} | iosPluginValid={iosPluginValid}";
            Debug.Log(summary);

            string outDir = Path.GetFullPath("Builds/Performance");
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, "mobile_build_validation.txt"), summary + Environment.NewLine);

            if (!ok) throw new Exception(summary);
        }

        private static void EnsureScenePrepared()
        {
            if (!File.Exists(Path.GetFullPath(BuildScenes[0])))
            {
                AmazingBricksProjectSetup.SetupAll(null);
            }
        }

        private static void ExecuteBuild(BuildPlayerOptions options, string label)
        {
            Debug.Log($"[AmazingBricksBuild] Starting {label} -> {options.locationPathName}");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[AmazingBricksBuild] {label} SUCCEEDED! Size: {summary.totalSize} bytes, Time: {summary.totalTime.TotalSeconds:F1}s -> {summary.outputPath}");
            }
            else
            {
                string err = $"[AmazingBricksBuild] {label} FAILED with result {summary.result} (Errors: {summary.totalErrors}, Warnings: {summary.totalWarnings})";
                Debug.LogError(err);
                throw new Exception(err);
            }
        }
    }
}
