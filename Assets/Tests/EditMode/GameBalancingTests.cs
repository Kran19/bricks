using NUnit.Framework;
using UnityEngine;

namespace AmazingBricks.Tests.EditMode
{
    /// <summary>
    /// Verifies the Endless Score-Based Arcade Architecture:
    /// Score 0–10 Very Easy -> 11–20 Easy -> 21–40 Normal -> 41–60 Intermediate -> 61–100 Hard/Expert -> 101+ Master,
    /// Patterns A–F progression, anti-repetition, 7-point survival validation, and forgiving hitboxes.
    /// </summary>
    public class GameBalancingTests
    {
        private GameConfig _config;
        private DifficultyConfig _curve;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<GameConfig>();
            _curve = ScriptableObject.CreateInstance<DifficultyConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_config);
            Object.DestroyImmediate(_curve);
        }

        [TestCase(0, DifficultyTier.VeryEasy)]
        [TestCase(10, DifficultyTier.VeryEasy)]
        [TestCase(11, DifficultyTier.Easy)]
        [TestCase(20, DifficultyTier.Easy)]
        [TestCase(21, DifficultyTier.Normal)]
        [TestCase(40, DifficultyTier.Normal)]
        [TestCase(41, DifficultyTier.Intermediate)]
        [TestCase(60, DifficultyTier.Intermediate)]
        [TestCase(61, DifficultyTier.HardExpert)]
        [TestCase(100, DifficultyTier.HardExpert)]
        [TestCase(101, DifficultyTier.Master)]
        [TestCase(500, DifficultyTier.Master)]
        public void ScoreBands_MatchEndlessProgressionSpec(int score, DifficultyTier expected)
        {
            DifficultyProfile p = _curve.Evaluate(score, _config.playfieldWidth);
            Assert.AreEqual(score, p.score);
            Assert.AreEqual(expected, p.tier);
        }

        [Test]
        public void ScoreByScore_EveryScoreGeneratesUniqueArrangementAndNeverRepeatsPrevious()
        {
            var settings = ObstaclePatternGenerator.Settings.FromConfig(_config, _curve);
            var gen = new ObstaclePatternGenerator(settings, 42);
            GateLayout prev = default;

            int threeSectionCount = 0;
            int offsetBarCount = 0;
            int blueSquareCount = 0;
            int movingBarCount = 0;
            int movingSquareCount = 0;
            int disappearingCount = 0;

            for (int score = 0; score <= 150; score++)
            {
                DifficultyProfile p = _curve.Evaluate(score, _config.playfieldWidth);
                GateLayout g = gen.Next(p, _curve);

                Assert.AreEqual(score, g.patternIndex, $"Score {score} must map to Pattern {score}.");
                Assert.IsFalse(string.IsNullOrEmpty(g.arrangementName), $"Score {score} must carry a named arrangement.");
                Assert.IsTrue(ObstaclePatternValidator.ValidateSurvival(g, p, settings, float.NegativeInfinity, out var failure),
                    $"Score {score} ({g.arrangementName}) failed survival validation: {failure}");

                if (score > 0)
                {
                    Assert.AreNotEqual(prev.arrangementSignature, g.arrangementSignature,
                        $"Score {score} ({g.arrangementName}) repeated immediately previous arrangement signature from Score {score - 1} ({prev.arrangementName}).");
                }

                // Verify specific curated milestones from Score 0–20 table:
                if (score == 0) Assert.AreEqual(0f, g.gapCenterX, 0.05f, "Score 0: large center gap.");
                if (score == 3 || score == 11 || score == 17)
                    Assert.Greater(Mathf.Abs(g.leftBarOffsetY - g.rightBarOffsetY), 0.35f, $"Score {score}: vertically offset horizontal bricks.");
                if (score == 9 || score == 14 || score == 20)
                    Assert.IsTrue(g.hasCenterBar, $"Score {score}: three-section horizontal brick gate.");
                if (score <= 20)
                {
                    Assert.AreEqual(0f, g.barDriftSpeed, $"Score {score}: bars remain static through Score 20.");
                    Assert.AreEqual(0f, g.smallBrickLower.driftSpeed, $"Score {score}: small bricks remain static through Score 20.");
                }
                if (score <= 40)
                {
                    Assert.AreEqual(0f, g.barDriftSpeed, $"Score {score}: moving horizontal bars unlock at Score 41+.");
                }

                if (g.hasCenterBar) threeSectionCount++;
                if (Mathf.Abs(g.leftBarOffsetY - g.rightBarOffsetY) > 0.2f) offsetBarCount++;
                if (g.smallBrickLower.themeIndexOverride == 2 || g.smallBrickUpper.themeIndexOverride == 2) blueSquareCount++;
                if (g.barDriftSpeed > 0.01f && g.barDriftAmplitude > 0.01f) movingBarCount++;
                if (g.smallBrickLower.driftSpeed > 0.01f || g.smallBrickUpper.driftSpeed > 0.01f) movingSquareCount++;
                if (g.smallBrickLower.blinkPeriod > 0.1f || g.smallBrickUpper.blinkPeriod > 0.1f) disappearingCount++;

                prev = g;
            }

            Assert.GreaterOrEqual(threeSectionCount, 5, "3-section gates appear in Score 9/14/20 and procedural play.");
            Assert.GreaterOrEqual(offsetBarCount, 6, "Vertically offset horizontal bars appear across bands.");
            Assert.GreaterOrEqual(blueSquareCount, 20, "Small blue square obstacles appear from Score 11+.");
            Assert.GreaterOrEqual(movingSquareCount, 20, "Small moving square obstacles appear from Score 21+.");
            Assert.GreaterOrEqual(movingBarCount, 5, "Moving horizontal bars appear from Score 41+.");
            Assert.GreaterOrEqual(disappearingCount, 10, "Disappearing bricks appear from Score 61+.");
        }

        [Test]
        public void Score0To10_IsVeryEasyWithStaticBricksFromScore0()
        {
            GameObject go = new GameObject("Score0Diff");
            try
            {
                DifficultyManager dm = go.AddComponent<DifficultyManager>();
                dm.Initialize(_config, _curve);
                var settings = ObstaclePatternGenerator.Settings.FromConfig(_config, _curve);

                for (int s = 0; s <= 10; s++)
                {
                    DifficultyProfile p = dm.Evaluate(s);
                    Assert.AreEqual(DifficultyTier.VeryEasy, p.tier);
                    Assert.GreaterOrEqual(p.safeGapPercent, 0.64f, $"Score {s} must keep large forgiving gaps.");
                    Assert.AreEqual(0f, p.brickDriftSpeed, $"Score {s} must have NO moving bricks.");
                    Assert.AreEqual(0f, p.disappearingChance, $"Score {s} must have NO disappearing bricks.");
                    Assert.AreEqual(0f, p.blueSquareChance, $"Score {s} uses classic purple/mint bricks before blue squares at 11.");
                    Assert.GreaterOrEqual(dm.ComputeReactionWindow(p.speedMultiplier), 0.82f);

                    var gen = new ObstaclePatternGenerator(settings, 42 + s);
                    GateLayout first = gen.Next(p, _curve, playerY: -0.35f);
                    Assert.AreEqual(_config.firstGateY, first.worldY, 1e-3f, "First gate spawns immediately visible on screen.");
                    Assert.IsTrue(first.smallBrickLower.active, $"Static brick must appear right at Score {s}.");
                    Assert.AreEqual(0f, first.smallBrickLower.driftSpeed);
                    Assert.AreEqual(0f, first.smallBrickLower.blinkPeriod);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Score11To20_IntroducesBlueSquareObstaclesAndScore21IntroducesVariedHeights()
        {
            var settings = ObstaclePatternGenerator.Settings.FromConfig(_config, _curve);

            // Score 11–20: small blue square obstacles appear, still zero movement.
            var gen15 = new ObstaclePatternGenerator(settings, 123);
            DifficultyProfile p15 = _curve.Evaluate(15, _config.playfieldWidth);
            int blueCount = 0;
            for (int i = 0; i < 40; i++)
            {
                GateLayout g = gen15.Next(p15, _curve);
                if (g.smallBrickLower.active && g.smallBrickLower.themeIndexOverride == 2) blueCount++;
                if (g.smallBrickUpper.active && g.smallBrickUpper.themeIndexOverride == 2) blueCount++;
                Assert.AreEqual(0f, g.barDriftSpeed);
                Assert.AreEqual(0f, g.smallBrickLower.driftSpeed);
            }
            Assert.Greater(blueCount, 10, "Score 11–20 must spawn small blue square obstacles.");

            // Score 21–40: varied obstacle bar heights appear (sleek vs thick) while staying single-jump clearable.
            var gen25 = new ObstaclePatternGenerator(settings, 456);
            DifficultyProfile p25 = _curve.Evaluate(25, _config.playfieldWidth);
            float minH = float.MaxValue;
            float maxH = float.MinValue;
            for (int i = 0; i < 60; i++)
            {
                GateLayout g = gen25.Next(p25, _curve);
                minH = Mathf.Min(minH, Mathf.Min(g.EffectiveLeftBarHeight, g.EffectiveRightBarHeight));
                maxH = Mathf.Max(maxH, Mathf.Max(g.EffectiveLeftBarHeight, g.EffectiveRightBarHeight));
            }
            Assert.Greater(maxH - minH, 0.12f, "Score 21+ must introduce visibly varied obstacle bar heights.");
        }

        [Test]
        public void ScoreProgression_UnlocksPatternsAToFProgressively()
        {
            var settings = ObstaclePatternGenerator.Settings.FromConfig(_config, _curve);

            bool HasPattern(int score, ObstaclePattern pattern)
            {
                var gen = new ObstaclePatternGenerator(settings, 777);
                DifficultyProfile p = _curve.Evaluate(score, _config.playfieldWidth);
                for (int i = 0; i < 300; i++)
                {
                    if (gen.Next(p, _curve).pattern == pattern) return true;
                }
                return false;
            }

            // Score 0–10: static patterns only, zero moving / narrow / disappearing
            Assert.IsTrue(HasPattern(5, ObstaclePattern.WideGap));
            Assert.IsTrue(HasPattern(5, ObstaclePattern.OffsetBricks));
            Assert.IsFalse(HasPattern(5, ObstaclePattern.MovingBricks));

            // Score 11–20: Pattern C (short & long) + blue squares unlocked, still zero moving
            Assert.IsTrue(HasPattern(15, ObstaclePattern.ShortAndLong));
            Assert.IsFalse(HasPattern(15, ObstaclePattern.MovingBricks));
            Assert.AreEqual(0f, _curve.Evaluate(20).brickDriftSpeed);

            // Score 21–40: Pattern D (moving small bricks) unlocked, no narrow passages or disappearing yet
            Assert.IsTrue(HasPattern(25, ObstaclePattern.MovingBricks));
            Assert.IsFalse(HasPattern(25, ObstaclePattern.NarrowPassages));
            Assert.IsFalse(HasPattern(25, ObstaclePattern.MovingAndDisappearing));

            // Score 41–60: Pattern E (narrow passages) + moving horizontal bars unlocked, no disappearing yet
            Assert.IsTrue(HasPattern(50, ObstaclePattern.NarrowPassages));
            Assert.IsFalse(HasPattern(50, ObstaclePattern.MovingAndDisappearing));

            // Score 61–100: Pattern F (moving + disappearing) unlocked, no dynamic Master timing yet
            Assert.IsTrue(HasPattern(80, ObstaclePattern.MovingAndDisappearing));
            Assert.IsFalse(_curve.Evaluate(80).allowDynamicTiming);

            // Score 101+: Master dynamic timing active
            Assert.IsTrue(_curve.Evaluate(101).allowDynamicTiming);
        }

        [Test]
        public void PatternGenerator_NeverRepeatsSamePatternThreeTimesInARow()
        {
            var settings = ObstaclePatternGenerator.Settings.FromConfig(_config, _curve);
            int[] testScores = { 5, 15, 30, 50, 80, 120 };
            foreach (int score in testScores)
            {
                var gen = new ObstaclePatternGenerator(settings, 100 + score);
                DifficultyProfile p = _curve.Evaluate(score, _config.playfieldWidth);
                ObstaclePattern prev1 = (ObstaclePattern)(-1);
                ObstaclePattern prev2 = (ObstaclePattern)(-2);
                for (int i = 0; i < 200; i++)
                {
                    ObstaclePattern cur = gen.Next(p, _curve).pattern;
                    if (i >= 2)
                    {
                        Assert.IsFalse(cur == prev1 && cur == prev2,
                            $"Pattern {cur} repeated 3 times in a row at score {score}, gate {i}.");
                    }
                    prev2 = prev1;
                    prev1 = cur;
                }
            }
        }

        [Test]
        public void ScoreCurve_IsSmoothAndGradualWithNoSuddenJumps()
        {
            DifficultyProfile prev = _curve.Evaluate(0, _config.playfieldWidth);
            for (int s = 1; s <= 180; s++)
            {
                DifficultyProfile cur = _curve.Evaluate(s, _config.playfieldWidth);
                Assert.GreaterOrEqual(cur.speedMultiplier, prev.speedMultiplier - 1e-4f);
                Assert.LessOrEqual(cur.speedMultiplier - prev.speedMultiplier, 0.015f, $"Speed spiked at score {s}");
                Assert.LessOrEqual(prev.safeGapPercent - cur.safeGapPercent, 0.015f, $"Gap shrank abruptly at score {s}");
                Assert.GreaterOrEqual(cur.gapWidth, _curve.minGapWidth);
                prev = cur;
            }
        }

        [Test]
        public void SurvivalValidator_EnforcesAllSurvivalRules()
        {
            var settings = ObstaclePatternGenerator.Settings.FromConfig(_config, _curve);
            DifficultyProfile p30 = _curve.Evaluate(30, _config.playfieldWidth);
            var gen = new ObstaclePatternGenerator(settings, 77);
            GateLayout valid = gen.Next(p30, _curve, playerY: 0f);

            Assert.IsTrue(ObstaclePatternValidator.ValidateSurvival(valid, p30, settings, 0f, out var ok));
            Assert.AreEqual(ObstaclePatternValidator.Failure.None, ok);

            // Never spawn directly on the player.
            GateLayout onPlayer = valid;
            onPlayer.worldY = 1.0f;
            Assert.IsFalse(ObstaclePatternValidator.ValidateSurvival(onPlayer, p30, settings, playerY: 0.5f, out var fPlayer));
            Assert.AreEqual(ObstaclePatternValidator.Failure.GateTooCloseToPlayer, fPlayer);

            // Never allow moving bricks before Score 21.
            DifficultyProfile p10 = _curve.Evaluate(10, _config.playfieldWidth);
            GateLayout earlyMover = valid;
            earlyMover.barDriftSpeed = 0f;
            earlyMover.barDriftAmplitude = 0f;
            earlyMover.smallBrickUpper = default;
            earlyMover.smallBrickLower = new SmallBrickLayout
            {
                active = true, size = settings.brickSize,
                localPosition = new Vector2(2.2f, valid.segmentHeight * 0.5f),
                minLocalX = 1.8f, maxLocalX = 2.4f,
                driftSpeed = 0.5f, driftAmplitude = 0.25f
            };
            Assert.IsFalse(ObstaclePatternValidator.ValidateSurvival(earlyMover, p10, settings, float.NegativeInfinity, out var fSpeed));
            Assert.AreEqual(ObstaclePatternValidator.Failure.ObstacleSpeedTooHigh, fSpeed);

            // Reject insufficient reaction time.
            DifficultyProfile tooFast = p30;
            tooFast.speedMultiplier = 3.5f;
            Assert.IsFalse(ObstaclePatternValidator.ValidateSurvival(valid, tooFast, settings, float.NegativeInfinity, out var fReact));
            Assert.AreEqual(ObstaclePatternValidator.Failure.InsufficientReactionTime, fReact);
        }

        [Test]
        public void Hitboxes_AreForgivingAndAccurate()
        {
            Assert.LessOrEqual(_config.playerColliderScale, 0.82f);
            Assert.GreaterOrEqual(_config.playerColliderScale, 0.72f);
            Assert.Greater(_config.brickColliderInset, 0f);
            Assert.Less(_config.PlayerCollisionHalfExtent, _config.playerSquareSize * 0.7071f);
        }
    }
}
