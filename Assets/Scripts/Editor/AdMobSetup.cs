using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace FruitSlasha.EditorTools
{
    /// <summary>
    /// Configures the Google Mobile Ads plugin without manual clicks:
    /// writes the AdMob Android app ID into the plugin's settings asset, enables Unity's custom
    /// Gradle templates so the External Dependency Manager can inject the Play Services
    /// dependencies, and resolves those dependencies before a build.
    /// </summary>
    public static class AdMobSetup
    {
        const string PluginsAndroid = "Assets/Plugins/Android";
        static readonly string[] Templates = { "mainTemplate.gradle", "gradleTemplate.properties", "settingsTemplate.gradle" };

        [MenuItem("FruitSlasha/Configure AdMob")]
        public static void Apply()
        {
            EnsureGradleTemplates();
            ConfigureAppId();
        }

        static Type FindType(string fullName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType(fullName, false);
                if (t != null) return t;
            }
            return null;
        }

        static void ConfigureAppId()
        {
            var type = FindType("GoogleMobileAds.Editor.GoogleMobileAdsSettings");
            if (type == null)
            {
                Debug.LogWarning("[FruitSlasha] Google Mobile Ads plugin not found; ads are disabled in this build.");
                return;
            }
            const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var load = type.GetMethod("LoadInstance", any);
            var settings = load != null ? load.Invoke(null, null) as UnityEngine.Object : null;
            if (settings == null)
            {
                Debug.LogError("[FruitSlasha] Could not load GoogleMobileAdsSettings.");
                return;
            }

            var prop = type.GetProperty("GoogleMobileAdsAndroidAppId", any);
            if (prop != null && prop.CanWrite) prop.SetValue(settings, AdsManager.AndroidAppId);

            // Belt and braces: also write the serialized field directly.
            var so = new SerializedObject(settings);
            var field = so.FindProperty("adMobAndroidAppId");
            if (field != null)
            {
                field.stringValue = AdsManager.AndroidAppId;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();

            string now = prop != null ? prop.GetValue(settings) as string : field?.stringValue;
            Debug.Log("[FruitSlasha] AdMob Android app ID set to: " + now);
        }

        static void EnsureGradleTemplates()
        {
            string engine;
            try { engine = BuildPipeline.GetPlaybackEngineDirectory(BuildTarget.Android, BuildOptions.None); }
            catch (Exception) { return; } // Android module not installed (e.g. Linux screenshot build)
            if (string.IsNullOrEmpty(engine)) return;
            string source = Path.Combine(engine, "Tools", "GradleTemplates");
            if (!Directory.Exists(source))
            {
                Debug.LogWarning("[FruitSlasha] Gradle templates not found at " + source);
                return;
            }
            Directory.CreateDirectory(PluginsAndroid);
            bool copied = false;
            foreach (var name in Templates)
            {
                string dst = Path.Combine(PluginsAndroid, name);
                string src = Path.Combine(source, name);
                if (File.Exists(dst) || !File.Exists(src)) continue;
                File.Copy(src, dst);
                copied = true;
                Debug.Log("[FruitSlasha] Enabled custom Gradle template " + name);
            }
            if (copied) AssetDatabase.Refresh();
        }

        /// <summary>Injects the Android dependencies (Play Services Ads, UMP) into the Gradle templates.</summary>
        public static void ResolveAndroidDependencies()
        {
            var resolver = FindType("GooglePlayServices.PlayServicesResolver");
            var method = resolver?.GetMethod("ResolveSync", BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(bool) }, null);
            if (method == null)
            {
                Debug.LogWarning("[FruitSlasha] External Dependency Manager not found; skipping Android dependency resolution.");
                return;
            }
            var ok = method.Invoke(null, new object[] { true });
            Debug.Log("[FruitSlasha] Android dependency resolution finished: " + ok);
            foreach (var name in Templates)
            {
                string path = Path.Combine(PluginsAndroid, name);
                if (!File.Exists(path)) continue;
                foreach (var line in File.ReadAllLines(path))
                    if (line.Contains("play-services-ads") || line.Contains("user-messaging-platform") || line.Contains("useAndroidX"))
                        Debug.Log("[FruitSlasha] " + name + ": " + line.Trim());
            }
        }
    }
}
