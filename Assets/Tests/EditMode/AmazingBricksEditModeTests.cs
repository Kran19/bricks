using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace AmazingBricks.Tests.EditMode
{
    public class AmazingBricksEditModeTests
    {
        private string _tempSavePath;

        [SetUp]
        public void SetUp()
        {
            _tempSavePath = Path.Combine(Path.GetTempPath(), $"amazing_bricks_test_{System.Guid.NewGuid():N}.json");
        }

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(_tempSavePath))
            {
                File.Delete(_tempSavePath);
            }
        }

        [Test]
        public void ScoreManager_AwardsPointsAndPreventsDuplicateGateScoring()
        {
            GameObject go = new GameObject("ScoreTest");
            try
            {
                GameConfig config = ScriptableObject.CreateInstance<GameConfig>();
                SaveManager save = go.AddComponent<SaveManager>();
                save.ConfigureForTesting(_tempSavePath, false);
                save.Load();

                ScoreManager score = go.AddComponent<ScoreManager>();
                score.Initialize(config, save);

                Assert.AreEqual(0, score.CurrentScore);
                Assert.AreEqual(0, score.BestScore);

                Assert.IsTrue(score.TryAddPointForGate(101));
                Assert.IsFalse(score.TryAddPointForGate(101), "Same gate ID must not score twice.");
                Assert.AreEqual(1, score.CurrentScore);
                Assert.AreEqual(1, score.BestScore);
                Assert.AreEqual(0, save.BestScore, "Best score is not written to disk mid-run.");
                score.CommitBestScore();
                Assert.AreEqual(1, save.BestScore, "Best score is persisted on commit (game over / pause).");

                for (int i = 0; i < 15; i++)
                {
                    Assert.IsTrue(score.TryAddPointForGate(200 + i));
                }

                Assert.AreEqual(16, score.CurrentScore);
                Assert.AreEqual(16, score.BestScore);
                Assert.AreEqual(RewardMedalType.Gold, score.GetCurrentRewardMedal());

                Object.DestroyImmediate(config);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void DifficultyManager_ScalesGapSpacingSpeedAndDriftWithScore()
        {
            GameObject go = new GameObject("DifficultyTest");
            GameConfig config = ScriptableObject.CreateInstance<GameConfig>();
            DifficultyConfig curve = ScriptableObject.CreateInstance<DifficultyConfig>();
            try
            {
                DifficultyManager diff = go.AddComponent<DifficultyManager>();
                diff.Initialize(config, curve);

                float initialGap = diff.GetGapWidth();
                float initialSpacing = diff.GetVerticalGateSpacing();
                float initialSpeed = diff.SpeedMultiplier;
                Assert.AreEqual(0f, diff.GetSmallBrickDriftSpeed(0), "Beginner bricks never move.");
                Assert.AreEqual(DifficultyStage.Beginner, diff.CurrentStage);

                diff.UpdateDifficultyForScore(320);
                Assert.AreEqual(DifficultyStage.Master, diff.CurrentStage);
                Assert.Less(diff.GetGapWidth(), initialGap);
                Assert.Less(diff.GetVerticalGateSpacing(), initialSpacing);
                Assert.Greater(diff.SpeedMultiplier, initialSpeed);
                Assert.Greater(diff.GetSmallBrickDriftSpeed(0), 0f);
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(config);
                Object.DestroyImmediate(curve);
            }
        }

        [Test]
        public void SaveManager_PersistsBestScoreAudioAndTutorialLocally()
        {
            GameObject go1 = new GameObject("SaveWriter");
            GameObject go2 = new GameObject("SaveReader");
            try
            {
                SaveManager writer = go1.AddComponent<SaveManager>();
                writer.ConfigureForTesting(_tempSavePath, false);
                writer.Load();
                writer.SetBestScore(27);
                writer.SetSoundEnabled(false);
                writer.SetMusicEnabled(false);
                writer.SetTutorialCompleted(true);

                SaveManager reader = go2.AddComponent<SaveManager>();
                reader.ConfigureForTesting(_tempSavePath, false);
                reader.Load();

                Assert.AreEqual(27, reader.BestScore);
                Assert.IsFalse(reader.SoundEnabled);
                Assert.IsFalse(reader.MusicEnabled);
                Assert.IsTrue(reader.TutorialCompleted);
            }
            finally
            {
                Object.DestroyImmediate(go1);
                Object.DestroyImmediate(go2);
            }
        }

        [Test]
        public void AudioManager_TogglesPersistPreferences()
        {
            GameObject go = new GameObject("AudioTest");
            try
            {
                SaveManager save = go.AddComponent<SaveManager>();
                save.ConfigureForTesting(_tempSavePath, false);
                save.Load();

                AudioManager audio = go.AddComponent<AudioManager>();
                audio.Initialize(save);

                Assert.IsTrue(audio.SoundEnabled);
                Assert.IsTrue(audio.MusicEnabled);

                audio.ToggleSound();
                audio.ToggleMusic();

                Assert.IsFalse(audio.SoundEnabled);
                Assert.IsFalse(audio.MusicEnabled);
                Assert.IsFalse(save.SoundEnabled);
                Assert.IsFalse(save.MusicEnabled);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ObstacleSpawner_GeneratesAlternatingGapsAndThemeColors()
        {
            GameObject go = new GameObject("SpawnerTest");
            try
            {
                GameConfig config = ScriptableObject.CreateInstance<GameConfig>();
                DifficultyManager diff = go.AddComponent<DifficultyManager>();
                diff.Initialize(config);

                ObstacleSpawner spawner = go.AddComponent<ObstacleSpawner>();
                spawner.Initialize(config, null, go.transform);

                GateLayout gate0 = spawner.BuildNextGateLayout(diff);
                GateLayout gate1 = spawner.BuildNextGateLayout(diff);
                GateLayout gate2 = spawner.BuildNextGateLayout(diff);

                Assert.AreEqual(0f, gate0.gapCenterX, 0.05f, "Score 0 opens with a large centered gap.");
                Assert.Greater(gate1.gapCenterX, 0.1f, "Score 1 shifts gap to a slightly different position.");
                Assert.Less(gate2.gapCenterX, -0.1f, "Score 2 creates a long/short asymmetric opening.");
                Assert.AreEqual(config.pastelPurpleColor, gate0.color);
                Assert.AreEqual(config.pastelPurpleColor, gate1.color);
                Assert.AreEqual(config.lightMintGreenColor, gate2.color);
                Assert.Greater(gate1.worldY, gate0.worldY);
                Assert.AreEqual(ObstaclePattern.WideGap, gate0.pattern, "Gate 0 spawns Pattern 0 (wide center gap + static brick) right from Score 0.");
                Assert.IsTrue(gate0.smallBrickLower.active, "Floating brick appears right from Score 0.");
                Assert.AreEqual(0f, gate0.smallBrickLower.driftSpeed, "Score 0 bricks are completely static.");
                Assert.AreNotEqual(gate0.arrangementSignature, gate1.arrangementSignature, "Score 1 must differ from Score 0.");
                Assert.AreNotEqual(gate1.arrangementSignature, gate2.arrangementSignature, "Score 2 must differ from Score 1.");
                Assert.AreEqual(gate1.gapCenterX, gate0.nextGapCenterX, 0.0001f, "Corridor end matches the next gap.");

                Object.DestroyImmediate(config);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void MobileSafeArea_AppliesNotchedAndTabletSafeAreaAnchors()
        {
            GameObject go = new GameObject("SafeAreaTest", typeof(RectTransform));
            try
            {
                MobileSafeArea safeArea = go.AddComponent<MobileSafeArea>();
                RectTransform rect = go.GetComponent<RectTransform>();

                // iPhone 15 Pro portrait safe area (top Dynamic Island + bottom home indicator)
                safeArea.ApplySafeArea(new Rect(0, 102, 1179, 2277), 1179, 2556);
                Assert.AreEqual(0f, rect.anchorMin.x, 0.001f);
                Assert.AreEqual(102f / 2556f, rect.anchorMin.y, 0.001f);
                Assert.AreEqual(1f, rect.anchorMax.x, 0.001f);
                Assert.AreEqual((102f + 2277f) / 2556f, rect.anchorMax.y, 0.001f);

                // iPad full-frame portrait safe area
                safeArea.ApplySafeArea(new Rect(0, 40, 1536, 1968), 1536, 2048);
                Assert.AreEqual(40f / 2048f, rect.anchorMin.y, 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void CameraFollow_ComputesResponsiveOrthographicSizeAcrossAspectRatios()
        {
            GameConfig config = ScriptableObject.CreateInstance<GameConfig>();
            try
            {
                float ortho9x16 = CameraFollow.ComputeOrthographicSize(9f / 16f, config);
                float orthoTallPhone = CameraFollow.ComputeOrthographicSize(1179f / 2556f, config);
                float orthoIPad = CameraFollow.ComputeOrthographicSize(1536f / 2048f, config);

                Assert.AreEqual(5.0f, ortho9x16, 0.01f);
                Assert.Greater(orthoTallPhone, ortho9x16, "Tall narrow phones should expand ortho size to preserve playfield width.");
                Assert.AreEqual(5.0f, orthoIPad, 0.01f);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void ShareManager_FormatsScoreMessageCleanly()
        {
            GameObject go = new GameObject("ShareTest");
            try
            {
                ShareManager share = go.AddComponent<ShareManager>();
                string msg = share.BuildShareMessage(12, 16);
                Assert.IsTrue(msg.Contains("12"));
                Assert.IsTrue(msg.Contains("16"));
                Assert.IsTrue(msg.Contains("AMAZING BRICKS"));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void UITheme_DefinesEveryColorAndTextStyleToken_WithBrandHexValues()
        {
            UIThemeConfig theme = ScriptableObject.CreateInstance<UIThemeConfig>();
            try
            {
                theme.ResetToDefaults();
                foreach (ColorToken token in System.Enum.GetValues(typeof(ColorToken)))
                {
                    Assert.AreNotEqual(Color.magenta, theme.GetColor(token), $"Colour token {token} is missing.");
                }

                foreach (TextStyleToken token in System.Enum.GetValues(typeof(TextStyleToken)))
                {
                    Assert.Greater(theme.GetTextStyle(token).size, 0f, $"Text style {token} is missing.");
                }

                Assert.AreEqual("FCFBFD", ColorUtility.ToHtmlStringRGB(theme.GetColor(ColorToken.Background)));
                Assert.AreEqual("F5F1F8", ColorUtility.ToHtmlStringRGB(theme.GetColor(ColorToken.BackgroundSecondary)));
                Assert.AreEqual("232129", ColorUtility.ToHtmlStringRGB(theme.GetColor(ColorToken.TextPrimary)));
                Assert.AreEqual("888391", ColorUtility.ToHtmlStringRGB(theme.GetColor(ColorToken.TextSecondary)));
                Assert.AreEqual("C793C4", ColorUtility.ToHtmlStringRGB(theme.GetColor(ColorToken.BrickPurple)));
                Assert.AreEqual("B4F0D0", ColorUtility.ToHtmlStringRGB(theme.GetColor(ColorToken.BrickMint)));
                Assert.AreEqual("F06462", ColorUtility.ToHtmlStringRGB(theme.GetColor(ColorToken.Coral)));
                Assert.AreEqual("78C864", ColorUtility.ToHtmlStringRGB(theme.GetColor(ColorToken.ActionPrimary)));
                Assert.AreEqual("7A9BF5", ColorUtility.ToHtmlStringRGB(theme.GetColor(ColorToken.ActionSecondary)));
                Assert.AreEqual("5EC2F2", ColorUtility.ToHtmlStringRGB(theme.GetColor(ColorToken.ActionShare)));
                Assert.AreEqual("F7B928", ColorUtility.ToHtmlStringRGB(theme.GetColor(ColorToken.Reward)));
            }
            finally
            {
                Object.DestroyImmediate(theme);
            }
        }

        [Test]
        public void GameConfig_ReportsRewardProgressTowardNextMedal()
        {
            GameConfig config = ScriptableObject.CreateInstance<GameConfig>();
            try
            {
                RewardProgress p = config.GetRewardProgress(12);
                Assert.AreEqual(RewardMedalType.Silver, p.current);
                Assert.IsTrue(p.hasNext);
                Assert.AreEqual(RewardMedalType.Gold, p.next);
                Assert.AreEqual(15, p.nextThreshold);
                Assert.AreEqual(0.4f, p.fraction, 0.001f);

                RewardProgress max = config.GetRewardProgress(99);
                Assert.AreEqual(RewardMedalType.Platinum, max.current);
                Assert.IsFalse(max.hasNext);

                Assert.AreEqual(0, config.GetObstacleThemeIndex(0));
                Assert.AreEqual(0, config.GetObstacleThemeIndex(1));
                Assert.AreEqual(1, config.GetObstacleThemeIndex(2));
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void UIAssetLibrary_AllPrefabsScenesAndArtResolve()
        {
            string[] required =
            {
                "Assets/Prefabs/UI/Components/PrimaryButton.prefab",
                "Assets/Prefabs/UI/Components/SecondaryButton.prefab",
                "Assets/Prefabs/UI/Components/IconButton.prefab",
                "Assets/Prefabs/UI/Components/ScoreCard.prefab",
                "Assets/Prefabs/UI/Components/BestScoreCard.prefab",
                "Assets/Prefabs/UI/Components/RewardCard.prefab",
                "Assets/Prefabs/UI/Components/MedalBadge.prefab",
                "Assets/Prefabs/UI/Components/NewBestBadge.prefab",
                "Assets/Prefabs/UI/Components/SoundToggle.prefab",
                "Assets/Prefabs/UI/Components/MusicToggle.prefab",
                "Assets/Prefabs/UI/Screens/MainMenuPanel.prefab",
                "Assets/Prefabs/UI/Screens/TutorialPanel.prefab",
                "Assets/Prefabs/UI/Screens/GameplayHUD.prefab",
                "Assets/Prefabs/UI/Screens/PauseOverlay.prefab",
                "Assets/Prefabs/UI/Screens/GameOverPanel.prefab",
                "Assets/Prefabs/UI/Screens/SettingsPanel.prefab",
                "Assets/Resources/DifficultyConfig.asset",
                "Assets/Resources/GameConfig.asset",
                "Assets/Scenes/AmazingBricks.unity",
                "Assets/Scenes/MainMenu.unity",
                "Assets/Scenes/Tutorial.unity",
                "Assets/Scenes/Gameplay.unity",
                "Assets/Scenes/Pause.unity",
                "Assets/Scenes/GameOver.unity",
                "Assets/Resources/UITheme.asset"
            };

            foreach (string path in required)
            {
                Assert.IsNotNull(UnityEditor.AssetDatabase.LoadMainAssetAtPath(path), $"Missing {path}");
            }

            // Every prefab must be free of missing scripts and missing sprite references.
            foreach (string path in required)
            {
                if (!path.EndsWith(".prefab")) continue;
                GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
                foreach (Transform t in prefab.GetComponentsInChildren<Transform>(true))
                {
                    Assert.AreEqual(0, UnityEditor.GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject), $"Missing script in {path}/{t.name}");
                }

                foreach (UnityEngine.UI.Image img in prefab.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                {
                    // Deactivated optional slots (e.g. the icon of a text-only button) are intentionally empty.
                    if (!img.gameObject.activeSelf || !img.enabled) continue;
                    bool spriteOptional = img.name == "Background" || img.name == "Scrim" || img.sprite == null && img.color.a == 0f;
                    if (!spriteOptional && img.GetComponent<UnityEngine.UI.Button>() == null)
                    {
                        Assert.IsNotNull(img.sprite, $"Image without sprite: {path}/{img.name}");
                    }
                }
            }

            UIThemeConfig theme = UnityEditor.AssetDatabase.LoadAssetAtPath<UIThemeConfig>("Assets/Resources/UITheme.asset");
            for (int i = 0; i < 6; i++)
            {
                Assert.IsNotNull(theme.fontWeights[i], $"Manrope SDF for weight {(FontWeightToken)i} missing");
            }
        }
    }
}
