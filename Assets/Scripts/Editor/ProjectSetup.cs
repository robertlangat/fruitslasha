using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FruitSlasha.EditorTools
{
    /// <summary>
    /// One-click project configuration: creates the boot scene, the tunable config asset,
    /// Android player settings, app icon, and makes sure the runtime shaders ship in builds.
    /// Runs automatically the first time the project is opened, and before every build.
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        public const string ScenePath = "Assets/Scenes/Main.unity";
        public const string ConfigPath = "Assets/Resources/FruitSlashaConfig.asset";
        public const string PackageName = "com.robertlangat.fruitslasha";
        public const string Version = "1.0.0";
        public const int VersionCode = 1;

        static readonly string[] RequiredShaders =
        {
            "Legacy Shaders/Specular",
            "Sprites/Default",
            "Unlit/Texture",
            "UI/Default",
        };

        static ProjectSetup()
        {
            // Defer so the asset database is ready.
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode) return;
                if (!File.Exists(ScenePath) || !File.Exists(ConfigPath)) Apply();
            };
        }

        [MenuItem("FruitSlasha/Setup Project")]
        public static void Apply()
        {
            EnsureScene();
            EnsureConfig();
            ConfigurePlayer();
            EnsureShaders();
            AdMobSetup.Apply();
            AssetDatabase.SaveAssets();
            Debug.Log("[FruitSlasha] Project setup complete.");
        }

        static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                var active = SceneManager.GetActiveScene();
                bool canReplace = !active.isDirty;
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, canReplace ? NewSceneMode.Single : NewSceneMode.Additive);
                EditorSceneManager.SaveScene(scene, ScenePath);
                if (!canReplace) EditorSceneManager.CloseScene(scene, true);
                AssetDatabase.Refresh();
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        static void EnsureConfig()
        {
            if (File.Exists(ConfigPath)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath));
            var cfg = ScriptableObject.CreateInstance<GameConfig>();
            AssetDatabase.CreateAsset(cfg, ConfigPath);
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "Robert Langat";
            PlayerSettings.productName = "FruitSlasha";
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.Android.bundleVersionCode = Mathf.Max(PlayerSettings.Android.bundleVersionCode, VersionCode);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, PackageName);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.runInBackground = false;
            PlayerSettings.SplashScreen.backgroundColor = new Color(0.063f, 0.204f, 0.259f);

            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Art/icon.png");
            if (icon != null)
            {
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            }

            // Settings without a stable public API are set through the serialized asset and skipped if absent.
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets != null && assets.Length > 0)
            {
                var so = new SerializedObject(assets[0]);
                SetInt(so, "androidRenderOutsideSafeArea", 1); // draw edge to edge; UI uses Screen.safeArea
                SetInt(so, "androidStartInFullscreen", 1);
                SetInt(so, "activeInputHandler", 0); // legacy Input Manager (touch + mouse)
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        static void SetInt(SerializedObject so, string name, int value)
        {
            var p = so.FindProperty(name);
            if (p == null) return;
            if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = value != 0;
            else if (p.propertyType == SerializedPropertyType.Integer || p.propertyType == SerializedPropertyType.Enum) p.intValue = value;
        }

        /// <summary>Adds the shaders the game creates materials from at runtime to "Always Included Shaders".</summary>
        static void EnsureShaders()
        {
            var settings = GraphicsSettings.GetGraphicsSettings();
            if (settings == null) return;
            var so = new SerializedObject(settings);
            var list = so.FindProperty("m_AlwaysIncludedShaders");
            if (list == null) return;
            foreach (var name in RequiredShaders)
            {
                var shader = Shader.Find(name);
                if (shader == null)
                {
                    Debug.LogWarning("[FruitSlasha] Shader not found: " + name);
                    continue;
                }
                bool present = false;
                for (int i = 0; i < list.arraySize; i++)
                    if (list.GetArrayElementAtIndex(i).objectReferenceValue == shader) present = true;
                if (present) continue;
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    /// <summary>Import rules: crisp UI art, uncompressed SFX, streamed music.</summary>
    public sealed class FruitSlashaImportRules : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Resources/Art/")) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.mipmapEnabled = assetPath.Contains("bg_");
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            bool big = assetPath.Contains("bg_");
            ti.maxTextureSize = big ? 2048 : 1024;
            ti.textureCompression = big ? TextureImporterCompression.Compressed : TextureImporterCompression.Uncompressed;
            ti.isReadable = assetPath.EndsWith("icon.png");
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Resources/Audio/")) return;
            var ai = (AudioImporter)assetImporter;
            var s = ai.defaultSampleSettings;
            bool music = assetPath.Contains("music_");
            s.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            s.quality = 0.6f;
            ai.defaultSampleSettings = s;
            ai.forceToMono = true;
        }
    }
}
