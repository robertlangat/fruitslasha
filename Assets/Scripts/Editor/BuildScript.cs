using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FruitSlasha.EditorTools
{
    /// <summary>
    /// Android builds from the menu or the command line.
    ///
    /// Debug APK (signed with Unity's debug key):
    ///   Unity -batchmode -quit -projectPath . -buildTarget Android \
    ///         -executeMethod FruitSlasha.EditorTools.BuildScript.BuildDebugApk
    ///
    /// Release AAB for Google Play (keystore passed by environment variables, never committed):
    ///   FS_KEYSTORE_PATH=... FS_KEYSTORE_PASS=... FS_KEY_ALIAS=... FS_KEY_PASS=... \
    ///   Unity -batchmode -quit -projectPath . -buildTarget Android \
    ///         -executeMethod FruitSlasha.EditorTools.BuildScript.BuildReleaseAab
    ///
    /// Also accepts GameCI arguments (-customBuildPath, -androidExportType, -androidKeystoreName, ...).
    /// </summary>
    public static class BuildScript
    {
        const string DefaultApk = "Builds/Android/FruitSlasha-debug.apk";
        const string DefaultAab = "Builds/Android/FruitSlasha-release.aab";

        [MenuItem("FruitSlasha/Build Debug APK")]
        public static void BuildDebugApk() => Build(false, Arg("-customBuildPath") ?? DefaultApk, false);

        [MenuItem("FruitSlasha/Build Release AAB (signed)")]
        public static void BuildReleaseAab() => Build(true, Arg("-customBuildPath") ?? DefaultAab, false);

        /// <summary>Entry point for GameCI's unity-builder (buildMethod input).</summary>
        public static void BuildFromCI()
        {
            string type = Arg("-androidExportType") ?? "androidPackage";
            bool aab = type == "androidAppBundle";
            string path = Arg("-customBuildPath") ?? (aab ? DefaultAab : DefaultApk);
            Build(aab, path, false);
        }

        /// <summary>Linux desktop build used only to capture store screenshots in CI.</summary>
        public static void BuildLinuxScreenshots()
        {
            ProjectSetup.Apply();
            string path = Arg("-customBuildPath") ?? "Builds/Linux/FruitSlasha";
            if (!path.EndsWith(".x86_64")) path += ".x86_64";
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1080;
            PlayerSettings.defaultScreenHeight = 1920;
            PlayerSettings.resizableWindow = false;
            PlayerSettings.runInBackground = true; // the virtual display never gives the window focus
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ProjectSetup.ScenePath },
                locationPathName = path,
                target = BuildTarget.StandaloneLinux64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            });
            Debug.Log("[FruitSlasha] Linux build: " + report.summary.result + " -> " + path);
            if (report.summary.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
        }

        static void Build(bool appBundle, string outputPath, bool development)
        {
            ProjectSetup.Apply();

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);

            EditorUserBuildSettings.buildAppBundle = appBundle;
            ConfigureSigning(appBundle);
            ConfigureVersionCode();
            ConfigureTestAds(!appBundle);
            AdMobSetup.ResolveAndroidDependencies();

            // GameCI passes the build path without an extension in some setups.
            string ext = appBundle ? ".aab" : ".apk";
            if (!outputPath.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
            {
                if (Directory.Exists(outputPath) || !Path.HasExtension(outputPath))
                    outputPath = Path.Combine(outputPath, "FruitSlasha" + ext);
                else
                    outputPath = Path.ChangeExtension(outputPath, ext);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath)));

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ProjectSetup.ScenePath },
                locationPathName = outputPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = development ? BuildOptions.Development : BuildOptions.None,
            };

            Debug.Log($"[FruitSlasha] Building {(appBundle ? "AAB" : "APK")} → {outputPath}");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            Debug.Log($"[FruitSlasha] Build result: {summary.result}, size {summary.totalSize / (1024f * 1024f):0.0} MB, " +
                      $"errors {summary.totalErrors}, time {summary.totalTime}");
            if (summary.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
        }

        static void ConfigureSigning(bool release)
        {
            string keystore = Arg("-androidKeystoreName") ?? Environment.GetEnvironmentVariable("FS_KEYSTORE_PATH");
            string storePass = Arg("-androidKeystorePass") ?? Environment.GetEnvironmentVariable("FS_KEYSTORE_PASS");
            string alias = Arg("-androidKeyaliasName") ?? Environment.GetEnvironmentVariable("FS_KEY_ALIAS");
            string aliasPass = Arg("-androidKeyaliasPass") ?? Environment.GetEnvironmentVariable("FS_KEY_PASS");

            bool haveKey = !string.IsNullOrEmpty(keystore) && File.Exists(keystore) &&
                           !string.IsNullOrEmpty(alias) && !string.IsNullOrEmpty(storePass);
            if (haveKey)
            {
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = Path.GetFullPath(keystore);
                PlayerSettings.Android.keystorePass = storePass;
                PlayerSettings.Android.keyaliasName = alias;
                PlayerSettings.Android.keyaliasPass = string.IsNullOrEmpty(aliasPass) ? storePass : aliasPass;
                Debug.Log("[FruitSlasha] Signing with keystore " + Path.GetFileName(keystore));
            }
            else
            {
                PlayerSettings.Android.useCustomKeystore = false;
                if (release)
                    Debug.LogWarning("[FruitSlasha] No keystore supplied: the AAB will be debug-signed and Google Play will reject it. " +
                                     "Set FS_KEYSTORE_PATH, FS_KEYSTORE_PASS, FS_KEY_ALIAS and FS_KEY_PASS.");
            }
        }

        /// <summary>CI passes -androidVersionCode (the workflow run number) so every upload is higher.</summary>
        static void ConfigureVersionCode()
        {
            string raw = Arg("-androidVersionCode") ?? Environment.GetEnvironmentVariable("FS_VERSION_CODE");
            if (int.TryParse(raw, out int code) && code > 0)
            {
                PlayerSettings.Android.bundleVersionCode = code;
            }
            Debug.Log($"[FruitSlasha] Version {PlayerSettings.bundleVersion} (code {PlayerSettings.Android.bundleVersionCode})");
        }

        /// <summary>APKs for testing always show Google test ads; Play Store bundles use the real ad units.</summary>
        static void ConfigureTestAds(bool testAds)
        {
            var target = UnityEditor.Build.NamedBuildTarget.Android;
            var defines = new System.Collections.Generic.List<string>(
                PlayerSettings.GetScriptingDefineSymbols(target).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries));
            defines.Remove("FS_TEST_ADS");
            if (testAds) defines.Add("FS_TEST_ADS");
            PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", defines));
            Debug.Log("[FruitSlasha] Test ads: " + testAds);
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            return null;
        }
    }
}
