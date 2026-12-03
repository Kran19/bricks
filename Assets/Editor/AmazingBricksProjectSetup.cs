using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace AmazingBricks.Editor
{
    /// <summary>
    /// One-click, deterministic project build: imports TMP essentials, creates Manrope SDF font assets and
    /// the UITheme token asset, configures every sprite import, generates component + screen prefabs,
    /// the playable AmazingBricks scene and the five standalone screen scenes.
    /// Menu: Amazing Bricks > Setup Complete Project.
    /// </summary>
    public static class AmazingBricksProjectSetup
    {
        public const string ConfigAssetPath = "Assets/Resources/GameConfig.asset";
        public const string DifficultyAssetPath = "Assets/Resources/DifficultyConfig.asset";
        public const string BrickPatternAssetPath = "Assets/Resources/BrickPatternConfig.asset";
        public const string ThemeAssetPath = "Assets/Resources/UITheme.asset";
        public const string MainScenePath = "Assets/Scenes/AmazingBricks.unity";
        public const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        public const string FontDir = "Assets/Fonts/Manrope";
        public const string FontAssetDir = "Assets/Fonts/Manrope/SDF";
        public const string TrailMaterialPath = "Assets/Art/Materials/JumpTrail.mat";

        public static readonly string[] ScreenSceneNames = { "MainMenu", "Tutorial", "Gameplay", "Pause", "GameOver", "Settings" };

        private static readonly string[] WeightNames = { "Light", "Regular", "Medium", "SemiBold", "Bold", "ExtraBold" };
        private const string Charset = " ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789.,:;!?'\"-+/()&%#*@·";
        private const int FontSamplingPointSize = 128;
        private const int FontAtlasPadding = 12;
        private const int FontAtlasSize = 2048;
        private const float FontMaterialSharpness = 0.28f;

        [MenuItem("Brick Rush/Setup Complete Project", priority = 0)]
        public static void SetupAll() => SetupAll(null);

        public static void SetupAll(Action onComplete)
        {
            if (!EnsureTmpEssentials(() => SetupAll(onComplete)))
            {
                Debug.Log("[AmazingBricksSetup] Importing TMP Essential Resources... setup will continue automatically.");
                return;
            }

            Debug.Log("[AmazingBricksSetup] Building Amazing Bricks premium UI system...");
            RemoveLegacyAssets();
            ConfigureImports();
            GameConfig config = CreateOrLoadConfig();
            UIThemeConfig theme = CreateOrLoadTheme();
            ConfigureMobilePlayerSettings(config);

            UIFactory.Theme = theme;
            UIFactory.Art = UiArt.Load();

            BuildComponentPrefabs();
            BuildRuntimeScene(config, theme);
            foreach (string screen in ScreenSceneNames)
            {
                BuildScreenScene(screen, config);
            }

            EditorBuildSettingsScene[] scenes = new EditorBuildSettingsScene[ScreenSceneNames.Length + 1];
            scenes[0] = new EditorBuildSettingsScene(MainScenePath, true);
            for (int i = 0; i < ScreenSceneNames.Length; i++)
            {
                scenes[i + 1] = new EditorBuildSettingsScene($"Assets/Scenes/{ScreenSceneNames[i]}.unity", false);
            }
            EditorBuildSettings.scenes = scenes;

            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            Debug.Log("[AmazingBricksSetup] Project setup completed successfully!");
            onComplete?.Invoke();
        }

        // ------------------------------------------------------------------ TextMeshPro

        private static bool EnsureTmpEssentials(Action continuation)
        {
            if (File.Exists(TmpSettingsPath))
            {
                return true;
            }

            string package = Path.GetFullPath("Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage");
            if (!File.Exists(package))
            {
                Debug.LogError($"[AmazingBricksSetup] TMP Essential Resources package not found at {package}");
                return false;
            }

            AssetDatabase.ImportPackageCallback done = null;
            AssetDatabase.ImportPackageFailedCallback failed = null;
            bool continued = false;
            void Finish()
            {
                AssetDatabase.importPackageCompleted -= done;
                AssetDatabase.importPackageFailed -= failed;
                if (continued) return;
                continued = true;
                EditorApplication.delayCall += () => continuation();
            }

            done = _ => Finish();
            failed = (_, error) =>
            {
                Debug.LogError($"[AmazingBricksSetup] TMP Essential Resources import failed: {error}");
                AssetDatabase.importPackageCompleted -= done;
                AssetDatabase.importPackageFailed -= failed;
            };
            AssetDatabase.importPackageCompleted += done;
            AssetDatabase.importPackageFailed += failed;
            AssetDatabase.ImportPackage(package, false);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            if (File.Exists(TmpSettingsPath))
            {
                // Imported synchronously (batch mode): continue in-line, never twice.
                continued = true;
                AssetDatabase.importPackageCompleted -= done;
                AssetDatabase.importPackageFailed -= failed;
                return true;
            }

            return false;
        }

        private static TMP_FontAsset CreateOrLoadFontAsset(string weight)
        {
            string path = $"{FontAssetDir}/Manrope-{weight} SDF.asset";
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null)
            {
                bool needsUpgrade = existing.atlasWidth < FontAtlasSize
                    || existing.atlasHeight < FontAtlasSize
                    || existing.faceInfo.pointSize < FontSamplingPointSize
                    || existing.atlasPadding < FontAtlasPadding;
                if (!needsUpgrade)
                {
                    ConfigureFontAssetSharpness(existing);
                    existing.TryAddCharacters(Charset);
                    EditorUtility.SetDirty(existing);
                    return existing;
                }

                // Rebuild low-res SDF atlas cleanly so text is razor-sharp at every DPI.
                AssetDatabase.DeleteAsset(path);
            }

            Font font = AssetDatabase.LoadAssetAtPath<Font>($"{FontDir}/Manrope-{weight}.ttf");
            if (font == null)
            {
                Debug.LogError($"[AmazingBricksSetup] Missing font file Manrope-{weight}.ttf");
                return null;
            }

            Directory.CreateDirectory(FontAssetDir);
            TMP_FontAsset fa = TMP_FontAsset.CreateFontAsset(
                font,
                FontSamplingPointSize,
                FontAtlasPadding,
                GlyphRenderMode.SDFAA,
                FontAtlasSize,
                FontAtlasSize,
                AtlasPopulationMode.Dynamic,
                true);
            fa.name = $"Manrope-{weight} SDF";
            AssetDatabase.CreateAsset(fa, path);

            if (fa.atlasTextures != null && fa.atlasTextures.Length > 0 && fa.atlasTextures[0] != null)
            {
                fa.atlasTextures[0].name = $"{fa.name} Atlas";
                AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
            }

            if (fa.material != null)
            {
                fa.material.name = $"{fa.name} Material";
                AssetDatabase.AddObjectToAsset(fa.material, fa);
            }

            ConfigureFontAssetSharpness(fa);
            fa.TryAddCharacters(Charset);
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            return fa;
        }

        private static void ConfigureFontAssetSharpness(TMP_FontAsset fa)
        {
            if (fa == null) return;
            if (fa.atlasTextures != null)
            {
                foreach (Texture2D tex in fa.atlasTextures)
                {
                    if (tex == null) continue;
                    tex.filterMode = FilterMode.Bilinear;
                    tex.anisoLevel = 1;
                    tex.mipMapBias = 0f;
                }
            }

            if (fa.material != null)
            {
                if (fa.material.HasProperty("_Sharpness"))
                {
                    fa.material.SetFloat("_Sharpness", FontMaterialSharpness);
                }
                EditorUtility.SetDirty(fa.material);
            }
        }

        private static UIThemeConfig CreateOrLoadTheme()
        {
            Directory.CreateDirectory("Assets/Resources");
            UIThemeConfig theme = AssetDatabase.LoadAssetAtPath<UIThemeConfig>(ThemeAssetPath);
            if (theme == null)
            {
                theme = ScriptableObject.CreateInstance<UIThemeConfig>();
                AssetDatabase.CreateAsset(theme, ThemeAssetPath);
            }

            theme.ResetToDefaults();
            theme.fontWeights = new TMP_FontAsset[WeightNames.Length];
            for (int i = 0; i < WeightNames.Length; i++)
            {
                theme.fontWeights[i] = CreateOrLoadFontAsset(WeightNames[i]);
            }

            // Give the Bold weight the regular and light weights as fallbacks for any missing glyphs.
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();
            return theme;
        }

        // ------------------------------------------------------------------ imports

        private static void RemoveLegacyAssets()
        {
            string[] legacy =
            {
                "Assets/Art/UI/PillButton.png", "Assets/Art/UI/PanelBorder.png",
                "Assets/Art/UI/CircleOutlineButton.png", "Assets/Art/UI/RoundedBrick.png"
            };
            foreach (string path in legacy)
            {
                if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path) != null)
                {
                    AssetDatabase.DeleteAsset(path);
                }
            }
        }

        private static readonly Dictionary<string, Vector4> UiBorders = new Dictionary<string, Vector4>
        {
            { "SoftCardSurface", new Vector4(112, 112, 112, 112) },
            { "SoftCardShadow", new Vector4(200, 200, 200, 200) },
            { "TactilePillFace", new Vector4(128, 0, 128, 0) },
            { "TactilePillShadow", new Vector4(128, 0, 128, 0) },
            { "AccentBar", new Vector4(24, 0, 24, 0) },
            { "RoundedSquareBrick", new Vector4(56, 56, 56, 56) },
            { "BadgePill", new Vector4(96, 0, 96, 0) }
        };

        private static void ConfigureImports()
        {
            AssetDatabase.Refresh();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art/UI" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string name = Path.GetFileNameWithoutExtension(path);
                UiBorders.TryGetValue(name, out Vector4 border);
                ConfigureSprite(path, 200f, border, FilterMode.Bilinear, 2048, uncompressedMobile: true);
            }

            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art/Medals" }))
            {
                ConfigureSprite(AssetDatabase.GUIDToAssetPath(guid), 200f, Vector4.zero, FilterMode.Bilinear, 1024, uncompressedMobile: true);
            }

            const string gp = "Assets/Art/Gameplay/";
            ConfigureSprite(gp + "Diamond.png", 512f, Vector4.zero, FilterMode.Bilinear, 512, uncompressedMobile: true);
            ConfigureSprite(gp + "WhiteSquare.png", 256f, Vector4.zero, FilterMode.Point, 256, uncompressedMobile: true);
            ConfigureSprite(gp + "PurpleBrick.png", 768f, new Vector4(88, 88, 88, 88), FilterMode.Bilinear, 512, uncompressedMobile: true);
            ConfigureSprite(gp + "MintBrick.png", 768f, new Vector4(88, 88, 88, 88), FilterMode.Bilinear, 512, uncompressedMobile: true);
            ConfigureSprite(gp + "BlueBrick.png", 768f, new Vector4(88, 88, 88, 88), FilterMode.Bilinear, 512, uncompressedMobile: true);
            ConfigureSprite(gp + "Particle.png", 512f, Vector4.zero, FilterMode.Bilinear, 128, uncompressedMobile: true);
            ConfigureSprite(gp + "JumpTrail.png", 512f, Vector4.zero, FilterMode.Bilinear, 512, uncompressedMobile: true);

            const string br = "Assets/Art/Brand/";
            ConfigureSprite(br + "Logo_Wordmark.png", 100f, Vector4.zero, FilterMode.Bilinear, 4096, uncompressedMobile: false);
            ConfigureSprite(br + "Logo_Lockup.png", 100f, Vector4.zero, FilterMode.Bilinear, 4096, uncompressedMobile: false);
            ConfigureSprite(br + "LogoMark.png", 100f, Vector4.zero, FilterMode.Bilinear, 1024, uncompressedMobile: true);
            ConfigureIcon(br + "AppIcon_1024.png");
            ConfigureIcon(br + "AppIcon_Foreground.png");
            ConfigureIcon(br + "AppIcon_Background.png");

            ConfigureAudioClip("Assets/Audio/sfx_jump.wav", AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.PCM);
            ConfigureAudioClip("Assets/Audio/sfx_score.wav", AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.PCM);
            ConfigureAudioClip("Assets/Audio/sfx_collision.wav", AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.PCM);
            ConfigureAudioClip("Assets/Audio/sfx_button.wav", AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.PCM);
            ConfigureAudioClip("Assets/Audio/sfx_new_record.wav", AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.ADPCM);
            ConfigureAudioClip("Assets/Audio/sfx_game_over.wav", AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.ADPCM);
            ConfigureAudioClip("Assets/Audio/sfx_level_up.wav", AudioClipLoadType.DecompressOnLoad, AudioCompressionFormat.ADPCM);
            ConfigureAudioClip("Assets/Audio/bgm_loop.wav", AudioClipLoadType.CompressedInMemory, AudioCompressionFormat.Vorbis);
            ConfigureIosNativePlugin("Assets/Plugins/iOS/AmazingBricksHaptics.mm");
            AssetDatabase.Refresh();
        }

        private static void ConfigureIosNativePlugin(string assetPath)
        {
            if (!(AssetImporter.GetAtPath(assetPath) is PluginImporter importer)) return;
            importer.SetCompatibleWithAnyPlatform(false);
            importer.SetCompatibleWithEditor(false);
            importer.SetCompatibleWithPlatform(BuildTarget.iOS, true);
            importer.SaveAndReimport();
        }

        private static void ConfigureSprite(string assetPath, float ppu, Vector4 border, FilterMode filter, int maxSize, bool uncompressedMobile = true)
        {
            if (!(AssetImporter.GetAtPath(assetPath) is TextureImporter importer))
            {
                Debug.LogWarning($"[AmazingBricksSetup] Missing texture at {assetPath}");
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            importer.spriteBorder = border;
            importer.filterMode = filter;
            importer.anisoLevel = 4;
            importer.mipmapEnabled = false;
            importer.ignoreMipmapLimit = true;
            importer.alphaIsTransparency = true;
            importer.sRGBTexture = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = maxSize;
            importer.npotScale = TextureImporterNPOTScale.None;

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            importer.SetTextureSettings(settings);

            // Keep UI/gameplay crisp without block-compression blur; use ASTC 4x4 only on huge 4K brand lockups.
            TextureImporterFormat mobileFormat = uncompressedMobile ? TextureImporterFormat.RGBA32 : TextureImporterFormat.ASTC_4x4;
            ConfigureMobileTextureOverride(importer, "Android", maxSize, mobileFormat);
            ConfigureMobileTextureOverride(importer, "iPhone", maxSize, mobileFormat);
            importer.SaveAndReimport();
        }

        private static void ConfigureMobileTextureOverride(TextureImporter importer, string platformName, int maxSize, TextureImporterFormat format)
        {
            TextureImporterPlatformSettings ps = importer.GetPlatformTextureSettings(platformName);
            ps.name = platformName;
            ps.overridden = true;
            ps.maxTextureSize = maxSize;
            ps.format = format;
            ps.compressionQuality = 100;
            importer.SetPlatformTextureSettings(ps);
        }

        private static void ConfigureIcon(string assetPath)
        {
            if (!(AssetImporter.GetAtPath(assetPath) is TextureImporter importer)) return;
            importer.textureType = TextureImporterType.Default;
            importer.mipmapEnabled = true;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 1024;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
        }

        private static void ConfigureAudioClip(string assetPath, AudioClipLoadType loadType, AudioCompressionFormat format)
        {
            if (!(AssetImporter.GetAtPath(assetPath) is AudioImporter importer)) return;
            AudioImporterSampleSettings sample = importer.defaultSampleSettings;
            sample.loadType = loadType;
            sample.compressionFormat = format;
            sample.quality = 0.85f;
            importer.defaultSampleSettings = sample;
            importer.forceToMono = true;
            importer.SaveAndReimport();
        }

        private static GameConfig CreateOrLoadConfig()
        {
            Directory.CreateDirectory("Assets/Resources");
            GameConfig config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigAssetPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<GameConfig>();
                AssetDatabase.CreateAsset(config, ConfigAssetPath);
            }

            CreateOrLoadDifficulty();
            CreateOrLoadBrickPatternConfig();

            // Pure white minimalist gameplay backdrop + original dark muted purple obstacles (#5D4873).
            Color darkPurple = BrickPatternConfig.DefaultObstaclePurple;
            config.backgroundColor = Color.white;
            config.playerColor = new Color(0.137f, 0.129f, 0.161f, 1f);
            config.obstaclePurpleColor = darkPurple;
            config.pastelPurpleColor = darkPurple;
            config.lightMintGreenColor = darkPurple;
            config.smallBlueBrickColor = darkPurple;

            // Original Amazing Bricks geometry, Score 0 layout, and fairness guards.
            config.playerStartPosition = new Vector2(0f, -3.20f);
            config.playerColliderScale = 0.78f;
            config.brickColliderInset = 0.02f;
            config.firstGateY = -1.20f;
            config.gateBarHeight = 0.54f;
            config.smallBrickSize = 0.46f;
            config.baseVerticalGateSpacing = 4.52f;
            config.minVerticalGateSpacing = 4.22f;
            config.baseGapWidth = 2.56f;
            config.minGapWidth = 2.00f;
            config.minSideBarWidth = 0.50f;
            config.minSpawnClearanceAbovePlayer = 1.95f;
            config.corridorTolerance = 0.36f;
            config.maxPathSlope = 0.65f;
            config.spawnAheadBuffer = 14.0f;
            config.obstaclePoolPrewarm = 12;
            config.onboardingOpenGates = 0;
            config.minReactionTime = 0.52f;
            EditorUtility.SetDirty(config);
            return config;
        }

        private static DifficultyConfig CreateOrLoadDifficulty()
        {
            Directory.CreateDirectory("Assets/Resources");
            DifficultyConfig d = AssetDatabase.LoadAssetAtPath<DifficultyConfig>(DifficultyAssetPath);
            if (d == null)
            {
                d = ScriptableObject.CreateInstance<DifficultyConfig>();
                AssetDatabase.CreateAsset(d, DifficultyAssetPath);
            }

            d.ResetToDefaults();
            EditorUtility.SetDirty(d);
            return d;
        }

        private static BrickPatternConfig CreateOrLoadBrickPatternConfig()
        {
            Directory.CreateDirectory("Assets/Resources");
            BrickPatternConfig p = AssetDatabase.LoadAssetAtPath<BrickPatternConfig>(BrickPatternAssetPath);
            if (p == null)
            {
                p = ScriptableObject.CreateInstance<BrickPatternConfig>();
                AssetDatabase.CreateAsset(p, BrickPatternAssetPath);
            }

            p.ResetToDefaults();
            EditorUtility.SetDirty(p);
            return p;
        }

        public static void ConfigureMobilePlayerSettings(GameConfig config = null)
        {
            PlayerSettings.companyName = "BrickRushStudio";
            PlayerSettings.productName = "Brick Rush";
            PlayerSettings.bundleVersion = "1.0.0";

            PlayerSettings.defaultScreenWidth = 1080;
            PlayerSettings.defaultScreenHeight = 1920;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.defaultIsNativeResolution = true;

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.brickrush.game");
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)25;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
            PlayerSettings.Android.renderOutsideSafeArea = true;

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.brickrush.game");
            PlayerSettings.iOS.buildNumber = "1";
            PlayerSettings.iOS.targetOSVersionString = "13.0";
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);

            PlayerSettings.SplashScreen.backgroundColor = new Color(0.988f, 0.984f, 0.992f, 1f);

            Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Brand/AppIcon_1024.png");
            if (icon != null)
            {
                PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            }
        }

        // ------------------------------------------------------------------ prefabs

        private static void BuildComponentPrefabs()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject staging = CreateCanvas("StagingCanvas", out _);
            ScreenBuilder.BuildComponentLibrary(staging.transform);
            UnityEngine.Object.DestroyImmediate(staging);
        }

        private static GameObject CreateCanvas(string name, out RectTransform safeArea)
        {
            GameObject canvasObj = new GameObject(name, typeof(RectTransform));
            canvasObj.layer = LayerMask.NameToLayer("UI");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            scaler.referencePixelsPerUnit = 100f;
            canvasObj.AddComponent<ResponsiveCanvasScaler>();
            canvasObj.AddComponent<GraphicRaycaster>();

            GameObject safe = new GameObject("SafeAreaRoot", typeof(RectTransform));
            safe.layer = canvasObj.layer;
            safe.transform.SetParent(canvasObj.transform, false);
            safeArea = safe.GetComponent<RectTransform>();
            UIFactory.Stretch(safeArea);
            safe.AddComponent<MobileSafeArea>();
            return canvasObj;
        }

        private static Camera CreateCamera(GameConfig config)
        {
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            camObj.transform.position = new Vector3(0f, 0f, -10f);
            Camera cam = camObj.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = config.baseOrthographicSize;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = config != null ? config.backgroundColor : Color.white;
            camObj.AddComponent<AudioListener>();
            return cam;
        }

        private static void CreateEventSystem()
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            es.AddComponent<InputSystemUIInputModule>();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }

        private static Material CreateOrLoadTrailMaterial()
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(TrailMaterialPath);
            if (mat == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(TrailMaterialPath));
                mat = new Material(Shader.Find("Sprites/Default"));
                AssetDatabase.CreateAsset(mat, TrailMaterialPath);
            }

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Gameplay/JumpTrail.png");
            mat.mainTexture = tex;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------ runtime scene

        private static void BuildRuntimeScene(GameConfig config, UIThemeConfig theme)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            UiArt art = UIFactory.Art;

            Camera cam = CreateCamera(config);
            CameraFollow cameraFollow = cam.gameObject.AddComponent<CameraFollow>();

            GameObject systems = new GameObject("Systems");
            GameManager gameManager = systems.AddComponent<GameManager>();
            GameStateManager stateManager = systems.AddComponent<GameStateManager>();
            SaveManager saveManager = systems.AddComponent<SaveManager>();
            AudioManager audioManager = systems.AddComponent<AudioManager>();
            HapticsManager hapticsManager = systems.AddComponent<HapticsManager>();
            ScoreManager scoreManager = systems.AddComponent<ScoreManager>();
            DifficultyManager difficultyManager = systems.AddComponent<DifficultyManager>();
            ShareManager shareManager = systems.AddComponent<ShareManager>();
            audioManager.ConfigureClips(
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/sfx_jump.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/sfx_score.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/sfx_collision.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/sfx_button.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/bgm_loop.wav"));
            audioManager.ConfigureExtraClips(
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/sfx_new_record.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/sfx_game_over.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/sfx_level_up.wav"));
            DifficultyConfig difficultyConfig = CreateOrLoadDifficulty();

            // Player: physics root (rotated square collider) + upright faceted diamond visual + trail + FX
            GameObject player = new GameObject("Player");
            player.transform.position = new Vector3(config.playerStartPosition.x, config.playerStartPosition.y, 0f);
            player.transform.rotation = Quaternion.Euler(0f, 0f, 45f);
            player.transform.localScale = Vector3.one * config.playerSquareSize;
            player.AddComponent<Rigidbody2D>();
            player.AddComponent<BoxCollider2D>();
            PlayerPhysics physics = player.AddComponent<PlayerPhysics>();
            PlayerController playerController = player.AddComponent<PlayerController>();

            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(player.transform, false);
            visual.transform.localRotation = Quaternion.Euler(0f, 0f, -45f);
            visual.transform.localScale = Vector3.one * 1.56f;
            SpriteRenderer visualRenderer = visual.AddComponent<SpriteRenderer>();
            visualRenderer.sprite = art.diamond;
            visualRenderer.sortingOrder = 10;
            playerController.ConfigureVisual(visualRenderer, false);

            GameObject trailObj = new GameObject("JumpTrail");
            trailObj.transform.SetParent(player.transform, false);
            TrailRenderer trail = trailObj.AddComponent<TrailRenderer>();
            trail.material = CreateOrLoadTrailMaterial();
            trail.time = 0.22f;
            trail.minVertexDistance = 0.03f;
            trail.widthMultiplier = 0.34f;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            trail.numCapVertices = 4;
            trail.textureMode = LineTextureMode.Stretch;
            trail.sortingOrder = 9;
            trail.emitting = false;
            Gradient g = new Gradient();
            Color ink = theme.GetColor(ColorToken.PlayerInk);
            g.SetKeys(new[] { new GradientColorKey(ink, 0f), new GradientColorKey(ink, 1f) },
                new[] { new GradientAlphaKey(0.22f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = g;

            PlayerFx fx = player.AddComponent<PlayerFx>();
            fx.Configure(playerController, physics, trail, art.particle, new[]
            {
                theme.GetColor(ColorToken.PlayerInk), theme.GetColor(ColorToken.BrickPurple),
                theme.GetColor(ColorToken.BrickMint), theme.GetColor(ColorToken.Coral)
            });

            GameObject obstacles = new GameObject("Obstacles");
            BrickPatternConfig brickPatternConfig = CreateOrLoadBrickPatternConfig();
            ObstacleSpawner spawner = obstacles.AddComponent<ObstacleSpawner>();
            spawner.ConfigureBrickSprites(art.purpleBrick, art.mintBrick, art.blueBrick);
            spawner.ConfigurePatternConfig(brickPatternConfig, true);
            BrickPoolManager poolManager = obstacles.AddComponent<BrickPoolManager>();
            poolManager.Initialize(art.whiteSquare, new[] { art.purpleBrick, art.mintBrick, art.blueBrick }, obstacles.transform, 0);
            ObstacleManager obstacleManager = obstacles.AddComponent<ObstacleManager>();

            CreateEventSystem();

            GameObject canvas = CreateCanvas("UICanvas", out RectTransform safe);
            GameplayHudController hud = ScreenBuilder.BuildHud(safe);
            TutorialController tutorial = ScreenBuilder.BuildTutorial(safe);
            MainMenuController menu = ScreenBuilder.BuildMainMenu(safe);
            SettingsController settings = ScreenBuilder.BuildSettings(safe);
            PauseMenuController pause = ScreenBuilder.BuildPause(safe);
            GameOverController gameOver = ScreenBuilder.BuildGameOver(safe);

            ScreenBuilder.SaveScreen(hud.gameObject);
            ScreenBuilder.SaveScreen(tutorial.gameObject);
            ScreenBuilder.SaveScreen(menu.gameObject);
            ScreenBuilder.SaveScreen(settings.gameObject);
            ScreenBuilder.SaveScreen(pause.gameObject);
            ScreenBuilder.SaveScreen(gameOver.gameObject);

            gameManager.ConfigureReferences(config, art.whiteSquare, stateManager, saveManager, audioManager, scoreManager,
                difficultyManager, shareManager, cameraFollow, playerController, obstacleManager, spawner);
            gameManager.ConfigureExtras(difficultyConfig, hapticsManager);
            gameManager.ConfigureUI(menu, tutorial, hud, pause, gameOver, settings);

            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, MainScenePath);
        }

        // ------------------------------------------------------------------ standalone screen scenes

        private static void BuildScreenScene(string screenName, GameConfig config)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            CreateCamera(config);
            CreateEventSystem();
            GameObject canvas = CreateCanvas("UICanvas", out RectTransform safe);

            MainMenuController menu = null;
            TutorialController tutorial = null;
            GameplayHudController hud = null;
            PauseMenuController pause = null;
            GameOverController gameOver = null;
            SettingsController settings = null;
            PreviewScreen preview = PreviewScreen.MainMenu;

            switch (screenName)
            {
                case "MainMenu":
                    preview = PreviewScreen.MainMenu;
                    menu = ScreenBuilder.InstantiateScreen("MainMenuPanel", safe).GetComponent<MainMenuController>();
                    break;
                case "Tutorial":
                    preview = PreviewScreen.Tutorial;
                    BuildSampleWorld(false);
                    tutorial = ScreenBuilder.InstantiateScreen("TutorialPanel", safe).GetComponent<TutorialController>();
                    break;
                case "Gameplay":
                    preview = PreviewScreen.Gameplay;
                    BuildSampleWorld(true);
                    hud = ScreenBuilder.InstantiateScreen("GameplayHUD", safe).GetComponent<GameplayHudController>();
                    break;
                case "Pause":
                    preview = PreviewScreen.Pause;
                    BuildSampleWorld(true);
                    hud = ScreenBuilder.InstantiateScreen("GameplayHUD", safe).GetComponent<GameplayHudController>();
                    pause = ScreenBuilder.InstantiateScreen("PauseOverlay", safe).GetComponent<PauseMenuController>();
                    break;
                case "GameOver":
                    preview = PreviewScreen.GameOver;
                    gameOver = ScreenBuilder.InstantiateScreen("GameOverPanel", safe).GetComponent<GameOverController>();
                    break;
                case "Settings":
                    preview = PreviewScreen.Settings;
                    menu = ScreenBuilder.InstantiateScreen("MainMenuPanel", safe).GetComponent<MainMenuController>();
                    settings = ScreenBuilder.InstantiateScreen("SettingsPanel", safe).GetComponent<SettingsController>();
                    break;
            }

            GameObject bootstrapObj = new GameObject("ScreenPreview");
            ScreenPreviewBootstrap bootstrap = bootstrapObj.AddComponent<ScreenPreviewBootstrap>();
            // Re-resolve the config after NewScene (which unloads unused assets) so sample data is never null.
            GameConfig liveConfig = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigAssetPath);
            bootstrap.Configure(preview, liveConfig != null ? liveConfig : config, menu, tutorial, hud, pause, gameOver);
            bootstrap.ConfigureSettings(settings);
            bootstrap.ApplySampleState();

            EditorSceneManager.SaveScene(scene, $"Assets/Scenes/{screenName}.unity");
        }

        /// <summary>Static, perfectly aligned sample obstacle layout for the gameplay / pause screen scenes.</summary>
        private static void BuildSampleWorld(bool withObstacles)
        {
            UiArt art = UIFactory.Art;
            GameObject world = new GameObject("SampleWorld");

            GameObject player = new GameObject("PlayerDiamond");
            player.transform.SetParent(world.transform, false);
            player.transform.position = new Vector3(0f, -3.20f, 0f);
            player.transform.localScale = Vector3.one * 0.42f * 1.56f;
            SpriteRenderer pr = player.AddComponent<SpriteRenderer>();
            pr.sprite = art.diamond;
            pr.sortingOrder = 10;

            if (!withObstacles) return;

            const float half = 2.8125f + 24f;
            Color darkPurple = BrickPatternConfig.DefaultObstaclePurple;
            void Block(string name, float x, float y, float w, float h)
            {
                GameObject b = new GameObject(name);
                b.transform.SetParent(world.transform, false);
                b.transform.position = new Vector3(x, y, 0f);
                b.transform.localScale = new Vector3(w, h, 1f);
                SpriteRenderer sr = b.AddComponent<SpriteRenderer>();
                sr.sprite = art.whiteSquare;
                sr.drawMode = SpriteDrawMode.Simple;
                sr.color = darkPurple;
                sr.sortingOrder = 1;
            }

            // Original Amazing Bricks Score-0 showcase: flat dark muted purple opposing horizontal pairs + staggered small squares.
            const float barH = 0.54f;
            const float sq = 0.46f;
            // Gate 0 (y = -1.20): opposing horizontal bricks -> safe straddling passage (-0.18, width 2.66)
            Block("Gate0_Left", (-half + (-1.51f)) * 0.5f, -1.20f, (-1.51f) + half, barH);
            Block("Gate0_Right", (1.15f + half) * 0.5f, -1.20f, half - 1.15f, barH);
            // Two vertically staggered small purple squares between Gate 0 and Gate 1
            Block("Square_0a_Lower", 0.86f, 0.02f, sq, sq);
            Block("Square_0b_Upper", -0.62f, 2.13f, sq, sq);
            // Gate 1 (y = +3.32): alternating left brick + right opening -> passage (+0.66, width 2.52)
            Block("Gate1_Left", (-half + (-0.60f)) * 0.5f, 3.32f, (-0.60f) + half, barH);
            Block("Gate1_Right", (1.92f + half) * 0.5f, 3.32f, half - 1.92f, barH);
            // Upper small square above Gate 1
            Block("Square_1a_Top", -0.82f, 4.54f, sq, sq);
        }
    }
}
