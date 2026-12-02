using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace AmazingBricks.Tests.EditMode
{
    /// <summary>Difficulty curve, pattern fairness, state machine, persistence, score and tutorial logic.</summary>
    public class GameplaySystemsTests
    {
        private GameConfig _config;
        private DifficultyConfig _curve;
        private string _savePath;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _curve = ScriptableObject.CreateInstance<DifficultyConfig>();
            _savePath = Path.Combine(Path.GetTempPath(), $"ab_sys_{System.Guid.NewGuid():N}.json");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_config);
            Object.DestroyImmediate(_curve);
            foreach (string p in new[] { _savePath, _savePath + ".bak", _savePath + ".tmp" })
            {
                if (File.Exists(p)) File.Delete(p);
            }
        }

        // ------------------------------------------------------------------ difficulty

        [TestCase(0, DifficultyTier.VeryEasy, DifficultyStage.Beginner)]
        [TestCase(5, DifficultyTier.VeryEasy, DifficultyStage.Beginner)]
        [TestCase(6, DifficultyTier.Easy, DifficultyStage.Learning)]
        [TestCase(15, DifficultyTier.Easy, DifficultyStage.Learning)]
        [TestCase(16, DifficultyTier.Normal, DifficultyStage.Intermediate)]
        [TestCase(30, DifficultyTier.Normal, DifficultyStage.Intermediate)]
        [TestCase(31, DifficultyTier.Intermediate, DifficultyStage.Advanced)]
        [TestCase(60, DifficultyTier.Intermediate, DifficultyStage.Advanced)]
        [TestCase(61, DifficultyTier.HardExpert, DifficultyStage.Expert)]
        [TestCase(100, DifficultyTier.HardExpert, DifficultyStage.Expert)]
        [TestCase(101, DifficultyTier.Master, DifficultyStage.Master)]
        [TestCase(5000, DifficultyTier.Master, DifficultyStage.Master)]
        public void Difficulty_ScoreBandBoundariesMatchSpec(int score, DifficultyTier expectedTier, DifficultyStage expectedStage)
        {
            DifficultyProfile p = _curve.Evaluate(score);
            Assert.AreEqual(expectedTier, p.tier);
            Assert.AreEqual(expectedStage, p.stage);
            Assert.AreEqual(expectedStage, _curve.GetStage(score));
        }

        [Test]
        public void Difficulty_CurveIsSmoothMonotonicAndBounded()
        {
            DifficultyProfile prev = _curve.Evaluate(0);
            for (int s = 1; s <= 220; s++)
            {
                DifficultyProfile p = _curve.Evaluate(s);
                Assert.GreaterOrEqual(p.speedMultiplier, prev.speedMultiplier - 1e-5f, $"speed decreased at {s}");
                Assert.LessOrEqual(p.gapWidth, prev.gapWidth + 1e-5f, $"gap widened at {s}");
                Assert.LessOrEqual(p.gateSpacing, prev.gateSpacing + 1e-5f, $"spacing grew at {s}");
                Assert.Less(Mathf.Abs(p.speedMultiplier - prev.speedMultiplier), 0.015f, $"speed jump at {s}");
                Assert.Less(Mathf.Abs(p.gapWidth - prev.gapWidth), 0.05f, $"gap jump at {s}");
                Assert.Less(Mathf.Abs(p.gateSpacing - prev.gateSpacing), 0.06f, $"spacing jump at {s}");
                Assert.LessOrEqual(p.speedMultiplier, _curve.maxSpeedMultiplier + 1e-5f);
                Assert.GreaterOrEqual(p.gapWidth, _curve.minGapWidth - 1e-5f);
                prev = p;
            }

            Assert.AreEqual(_curve.Evaluate(_curve.plateauScore).speedMultiplier, _curve.Evaluate(9999).speedMultiplier, 1e-5f);
        }

        [Test]
        public void Difficulty_ReactionWindowStaysAboveMinimumAtEveryScore()
        {
            GameObject go = new GameObject("Diff");
            try
            {
                DifficultyManager diff = go.AddComponent<DifficultyManager>();
                diff.Initialize(_config, _curve);
                for (int s = 0; s <= 400; s += 5)
                {
                    DifficultyProfile p = diff.Evaluate(s);
                    float window = diff.ComputeReactionWindow(p.speedMultiplier);
                    Assert.GreaterOrEqual(window, _config.minReactionTime, $"reaction window {window:F2}s at score {s}");
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Difficulty_StageChangeEventFiresOncePerBoundary()
        {
            GameObject go = new GameObject("Diff");
            try
            {
                DifficultyManager diff = go.AddComponent<DifficultyManager>();
                diff.Initialize(_config, _curve);
                int events = 0;
                diff.OnStageChanged += (a, b) => { events++; Assert.AreEqual((int)a + 1, (int)b); };
                for (int s = 0; s <= 350; s++) diff.UpdateDifficultyForScore(s);
                Assert.AreEqual(5, events);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void JumpKinematics_ArcGeometryIsIndependentOfSpeed()
        {
            JumpKinematics a = JumpKinematics.FromConfig(_config, 1f);
            JumpKinematics b = JumpKinematics.FromConfig(_config, 1.25f);
            Assert.AreEqual(a.ApexHeight, b.ApexHeight, 1e-4f);
            Assert.AreEqual(a.HorizontalTravelThroughBand(1.0f), b.HorizontalTravelThroughBand(1.0f), 1e-4f);
            Assert.Less(b.TimeToApex, a.TimeToApex, "Higher speed plays the same arc faster.");
        }

        // ------------------------------------------------------------------ obstacle patterns

        private static readonly int[] StageScores = { 0, 15, 30, 50, 80, 120 };

        [Test]
        public void Patterns_AllGeneratedLayoutsPassAnalyticValidation([Values(1, 7, 42, 1337, 90210)] int seed)
        {
            var settings = ObstaclePatternGenerator.Settings.FromConfig(_config, _curve);
            foreach (int score in StageScores)
            {
                var gen = new ObstaclePatternGenerator(settings, seed);
                DifficultyProfile profile = _curve.Evaluate(score);
                for (int i = 0; i < 300; i++)
                {
                    GateLayout g = gen.Next(profile, _curve);
                    Assert.IsTrue(ObstaclePatternValidator.ValidateSurvival(g, profile, settings, float.NegativeInfinity, out var failure),
                        $"seed {seed} score {score} tier {profile.tier} gate {i} pattern {g.pattern}: {failure}");
                    Assert.GreaterOrEqual(g.gapWidth, _curve.minGapWidth - 1e-4f);
                }

                Assert.LessOrEqual(gen.FallbackCount, 15, $"too many fallbacks ({gen.FallbackCount}/300) at score {score}");
            }
        }

        [Test]
        public void Patterns_EverySegmentIsReachableWithHumanTapPacing([Values(3, 11, 2024)] int seed)
        {
            var settings = ObstaclePatternGenerator.Settings.FromConfig(_config);
            var search = ObstaclePatternValidator.SearchSettings.Default;
            int checkedSegments = 0;

            foreach (int score in StageScores)
            {
                var gen = new ObstaclePatternGenerator(settings, seed);
                DifficultyProfile profile = _curve.Evaluate(score);
                JumpKinematics k = JumpKinematics.FromConfig(_config, profile.speedMultiplier);

                GateLayout prev = gen.Next(profile, _curve);
                for (int i = 0; i < 24; i++)
                {
                    GateLayout next = gen.Next(profile, _curve);
                    bool ok = ObstaclePatternValidator.IsReachable(prev, next, settings, k, search, out int nodes);
                    Assert.IsTrue(ok, $"Unreachable segment: seed {seed} score {score} gate {prev.gateIndex} pattern {prev.pattern} " +
                                      $"gap {prev.gapCenterX:F2}->{next.gapCenterX:F2} w {prev.gapWidth:F2} spacing {prev.segmentHeight:F2} nodes {nodes}");
                    checkedSegments++;
                    prev = next;
                }
            }

            Assert.AreEqual(StageScores.Length * 24, checkedSegments);
        }

        [Test]
        public void Patterns_ValidatorRejectsImpossibleLayouts()
        {
            var settings = ObstaclePatternGenerator.Settings.FromConfig(_config);
            var gen = new ObstaclePatternGenerator(settings, 5);
            GateLayout g = gen.Next(_curve.Evaluate(150), _curve);

            GateLayout narrow = g;
            narrow.gapWidth = 0.8f;
            Assert.IsFalse(ObstaclePatternValidator.ValidateLayout(narrow, settings, out var f1));
            Assert.AreEqual(ObstaclePatternValidator.Failure.GapTooNarrow, f1);

            GateLayout blocked = g;
            blocked.pattern = ObstaclePattern.OffsetBricks;
            float midY = blocked.segmentHeight * 0.5f;
            blocked.smallBrickLower = new SmallBrickLayout
            {
                active = true, size = settings.brickSize,
                localPosition = new Vector2(ObstaclePatternGenerator.PathX(blocked, midY), midY),
                minLocalX = -2f, maxLocalX = 2f
            };
            Assert.IsFalse(ObstaclePatternValidator.ValidateLayout(blocked, settings, out var f2));
            Assert.AreEqual(ObstaclePatternValidator.Failure.BrickInCorridor, f2);

            // And the exhaustive search agrees that a fully closed gate cannot be passed.
            GateLayout closed = g;
            closed.gapWidth = 0.3f;
            GateLayout next = gen.Next(_curve.Evaluate(150), _curve);
            Assert.IsFalse(ObstaclePatternValidator.IsReachable(closed, next, settings,
                JumpKinematics.FromConfig(_config, 1f), ObstaclePatternValidator.SearchSettings.Default, out _));
        }

        [Test]
        public void Patterns_StagesUseExpectedFamiliesAndAreDeterministic()
        {
            // Score 0–5: static patterns only, zero moving / narrow / disappearing
            var settings = ObstaclePatternGenerator.Settings.FromConfig(_config);
            var counts = new int[6];
            var gen = new ObstaclePatternGenerator(settings, 99);
            for (int i = 0; i < 200; i++) counts[(int)gen.Next(_curve.Evaluate(5), _curve).pattern]++;
            Assert.AreEqual(0, counts[(int)ObstaclePattern.MovingBricks] + counts[(int)ObstaclePattern.NarrowPassages] + counts[(int)ObstaclePattern.MovingAndDisappearing],
                "Score 0–5 uses only simple static patterns.");

            counts = new int[6];
            gen = new ObstaclePatternGenerator(settings, 99);
            for (int i = 0; i < 400; i++) counts[(int)gen.Next(_curve.Evaluate(120), _curve).pattern]++;
            Assert.Greater(counts[(int)ObstaclePattern.NarrowPassages], 0, "Master (101+) uses narrow passages.");
            Assert.Greater(counts[(int)ObstaclePattern.MovingAndDisappearing], 0, "Master (101+) uses moving + disappearing.");

            var a = new ObstaclePatternGenerator(settings, 1234);
            var b = new ObstaclePatternGenerator(settings, 1234);
            for (int i = 0; i < 100; i++)
            {
                GateLayout la = a.Next(_curve.Evaluate(i), _curve);
                GateLayout lb = b.Next(_curve.Evaluate(i), _curve);
                Assert.AreEqual(la.gapCenterX, lb.gapCenterX);
                Assert.AreEqual(la.pattern, lb.pattern);
                Assert.AreEqual(la.smallBrickLower.localPosition, lb.smallBrickLower.localPosition);
            }
        }

        [Test]
        public void ObstacleSpawner_PrewarmsPoolAndRecyclesWithoutCreatingObjects()
        {
            GameObject go = new GameObject("PoolTest");
            try
            {
                DifficultyManager diff = go.AddComponent<DifficultyManager>();
                diff.Initialize(_config, _curve);
                ObstacleSpawner spawner = go.AddComponent<ObstacleSpawner>();
                spawner.Initialize(_config, null, go.transform);
                int created = spawner.TotalCreated;
                Assert.AreEqual(_config.obstaclePoolPrewarm, created);

                var active = new System.Collections.Generic.Queue<ObstacleGate>();
                for (int i = 0; i < 500; i++)
                {
                    active.Enqueue(spawner.SpawnNextGate(diff));
                    if (active.Count > 7) spawner.ReturnToPool(active.Dequeue());
                }

                Assert.AreEqual(created, spawner.TotalCreated, "Gameplay must reuse pooled gates only.");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // ------------------------------------------------------------------ state machine

        [Test]
        public void StateMachine_EnforcesTransitionTable()
        {
            GameObject go = new GameObject("FSM");
            try
            {
                GameStateManager sm = go.AddComponent<GameStateManager>();
                Assert.AreEqual(GameState.Loading, sm.CurrentState);
                Assert.IsFalse(sm.TrySetState(GameState.Playing), "Loading cannot jump to Playing.");
                Assert.IsTrue(sm.TrySetState(GameState.MainMenu));
                Assert.IsFalse(sm.TrySetState(GameState.GameOver), "Menu cannot game-over.");
                Assert.IsTrue(sm.TrySetState(GameState.Ready));
                Assert.IsTrue(sm.TrySetState(GameState.Playing));
                Assert.IsFalse(sm.TrySetState(GameState.Ready), "No restart mid-run without pausing.");
                Assert.IsTrue(sm.TrySetState(GameState.Paused));
                Assert.IsTrue(sm.TrySetState(GameState.Playing));
                Assert.IsTrue(sm.TrySetState(GameState.GameOver));
                Assert.IsFalse(sm.TrySetState(GameState.GameOver), "Game over can only happen once.");
                Assert.IsFalse(sm.TrySetState(GameState.Playing), "Cannot resume a finished run.");
                Assert.AreEqual(1, sm.GameOverCount);
                Assert.AreEqual(1, sm.RunStartCount);
                Assert.IsTrue(sm.TrySetState(GameState.Ready));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // ------------------------------------------------------------------ score

        [Test]
        public void Score_NewRecordEventFiresOnceAndSummaryIsCorrect()
        {
            GameObject go = new GameObject("Score");
            try
            {
                SaveManager save = go.AddComponent<SaveManager>();
                save.ConfigureForTesting(_savePath, false);
                save.Load();
                save.SetBestScore(3);

                ScoreManager score = go.AddComponent<ScoreManager>();
                score.Initialize(_config, save);
                int records = 0;
                score.OnNewRecord += _ => records++;

                for (int i = 0; i < 6; i++) score.TryAddPointForGate(i + 1);
                Assert.AreEqual(1, records);
                RunSummary sum = score.BuildRunSummary();
                Assert.AreEqual(6, sum.score);
                Assert.AreEqual(6, sum.bestScore);
                Assert.AreEqual(3, sum.previousBest);
                Assert.IsTrue(sum.isNewBest);

                score.ResetCurrentScore();
                Assert.AreEqual(0, score.CurrentScore);
                Assert.AreEqual(6, save.BestScore, "Reset commits the record.");
                Assert.IsFalse(score.IsNewBestThisRun);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // ------------------------------------------------------------------ persistence

        [Test]
        public void Save_WritesVersionAndChecksumAndRecoversFromCorruption()
        {
            GameObject go = new GameObject("Save");
            try
            {
                SaveManager w = go.AddComponent<SaveManager>();
                w.ConfigureForTesting(_savePath, false);
                w.Load();
                w.SetBestScore(12);
                w.SetBestScore(40); // second write rotates the first into .bak

                string json = File.ReadAllText(_savePath);
                StringAssert.Contains($"\"version\": {SaveData.CurrentVersion}", json);
                StringAssert.Contains("\"checksum\"", json);
                Assert.IsTrue(File.Exists(_savePath + ".bak"));

                // Corrupt the primary file (truncated write / tampering) -> backup is used.
                File.WriteAllText(_savePath, json.Replace("\"bestScore\": 40", "\"bestScore\": 99999"));
                SaveManager r = go.AddComponent<SaveManager>();
                r.ConfigureForTesting(_savePath, false);
                r.Load();
                Assert.AreEqual("backup", r.LoadSource);
                Assert.AreEqual(12, r.BestScore);

                // Both unreadable -> safe defaults, no exception.
                File.WriteAllText(_savePath, "{ not json");
                File.WriteAllText(_savePath + ".bak", "");
                SaveManager d = go.AddComponent<SaveManager>();
                d.ConfigureForTesting(_savePath, false);
                Assert.DoesNotThrow(() => d.Load());
                Assert.AreEqual(0, d.BestScore);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Save_MigratesUnversionedV1Files()
        {
            File.WriteAllText(_savePath, "{\"bestScore\": 21, \"soundEnabled\": false, \"musicEnabled\": true, \"tutorialCompleted\": true}");
            GameObject go = new GameObject("Migrate");
            try
            {
                SaveManager s = go.AddComponent<SaveManager>();
                s.ConfigureForTesting(_savePath, false);
                s.Load();
                Assert.AreEqual(0, s.LoadedVersion);
                Assert.AreEqual(21, s.BestScore);
                Assert.IsFalse(s.SoundEnabled);
                Assert.IsTrue(s.HapticsEnabled, "New field defaults on migration.");
                Assert.IsTrue(s.HowToPlaySeen, "Players who finished the old tutorial skip HOW TO PLAY.");
                StringAssert.Contains($"\"version\": {SaveData.CurrentVersion}", File.ReadAllText(_savePath), "Migrated schema is persisted.");
                Assert.AreEqual(0, s.TotalObstaclesPassed);
                Assert.AreEqual(DifficultyTier.VeryEasy, s.BestTierReached);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // ------------------------------------------------------------------ tutorial coach

        [Test]
        public void TutorialCoach_ProgressesThroughStepsAndCompletesOnce()
        {
            var coach = new TutorialCoach(3);
            Assert.IsNull(coach.Begin(true, 0f), "Completed tutorial never shows again.");
            Assert.AreEqual(CoachStep.Completed, coach.Step);

            coach = new TutorialCoach(3);
            Assert.AreEqual(TutorialCoach.HintClimb, coach.Begin(false, 0f));
            Assert.IsNull(coach.OnPlayerProgress(0.5f, 1));
            Assert.AreEqual(TutorialCoach.HintGap, coach.OnPlayerProgress(2f, 2));
            Assert.AreEqual(TutorialCoach.HintScore, coach.OnScore(1, out bool c1));
            Assert.IsFalse(c1);
            Assert.IsNull(coach.OnScore(2, out _));
            Assert.AreEqual(TutorialCoach.CompletedToast, coach.OnScore(3, out bool c3));
            Assert.IsTrue(c3);
            Assert.IsNull(coach.OnScore(4, out bool c4));
            Assert.IsFalse(c4);
        }

        // ------------------------------------------------------------------ input

        [Test]
        public void Haptics_RespectsPreferenceAndRateLimit()
        {
            GameObject go = new GameObject("Haptics");
            try
            {
                SaveManager save = go.AddComponent<SaveManager>();
                save.ConfigureForTesting(_savePath, false);
                save.Load();
                HapticsManager h = go.AddComponent<HapticsManager>();
                h.Initialize(_config, save);
                Assert.IsTrue(h.Enabled);
                h.Pulse(HapticKind.Light);
                Assert.AreEqual(1, h.PulseCount);
                h.SetEnabled(false);
                h.Pulse(HapticKind.Heavy);
                Assert.AreEqual(1, h.PulseCount, "Disabled haptics never pulse.");
                Assert.IsFalse(save.HapticsEnabled, "Preference persisted.");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
