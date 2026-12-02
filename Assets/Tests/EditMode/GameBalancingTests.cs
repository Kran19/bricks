using NUnit.Framework;
using UnityEngine;

namespace AmazingBricks.Tests.EditMode
{
    /// <summary>
    /// Verifies the Score-Based Arcade Progression &amp; Fairness Guarantees:
    /// Score 0–5 Easy -> 6–15 Easy-Medium -> 16–30 Medium -> 31+ Gradual Escalation (Hard / Very Hard / Master),
    /// every-score uniqueness, anti-repetition, 7-point survival validation, and forgiving hitboxes.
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
        [TestCase(5, DifficultyTier.VeryEasy)]
        [TestCase(6, DifficultyTier.Easy)]
        [TestCase(15, DifficultyTier.Easy)]
        [TestCase(16, DifficultyTier.Normal)]
        [TestCase(30, DifficultyTier.Normal)]
        [TestCase(31, DifficultyTier.Intermediate)]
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

            int offsetBarCount = 0;
            int movingBarCount = 0;
            int movingSquareCount = 0;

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

                if (score == 0)
                {
                    Assert.IsTrue(g.smallBrickLower.active && g.smallBrickUpper.active,
                        "Score 0 opens with opposing horizontal bricks and two vertically staggered small squares.");
                }

                if (score <= 15)
                {
                    Assert.AreEqual(0f, g.barDriftSpeed, $"Score {score}: bars remain static through Score 15.");
                    Assert.AreEqual(0f, g.smallBrickLower.driftSpeed, $"Score {score}: small bricks remain static through Score 15.");
                }
                if (score <= 30)
                {
                    Assert.AreEqual(0f, g.barDriftSpeed, $"Score {score}: moving horizontal bars unlock at Score 31+.");
                }

                if (Mathf.Abs(g.leftBarOffsetY - g.rightBarOffsetY) > 0.1f) offsetBarCount++;
                if (g.barDriftSpeed > 0.01f && g.barDriftAmplitude > 0.01f) movingBarCount++;
                if (g.smallBrickLower.driftSpeed > 0.01f || g.smallBrickUpper.driftSpeed > 0.01f) movingSquareCount++;

                prev = g;
            }

            Assert.GreaterOrEqual(offsetBarCount, 6, "Vertically offset horizontal bars appear across bands.");
            Assert.GreaterOrEqual(movingSquareCount, 20, "Smooth moving small square obstacles appear from Score 16+.");
            Assert.GreaterOrEqual(movingBarCount, 3, "Smooth moving horizontal bars appear from Score 31+.");
        }

        [Test]
        public void Score0To5_IsEasyWithStaticPurpleBricksFromScore0()
        {
            GameObject go = new GameObject("Score0Diff");
            try
            {
                DifficultyManager dm = go.AddComponent<DifficultyManager>();
                dm.Initialize(_config, _curve);
                var settings = ObstaclePatternGenerator.Settings.FromConfig(_config, _curve);

                for (int s = 0; s <= 5; s++)
                {
                    DifficultyProfile p = dm.Evaluate(s);
                    Assert.AreEqual(DifficultyTier.VeryEasy, p.tier);
                    Assert.GreaterOrEqual(p.safeGapPercent, 0.42f, $"Score {s} must keep forgiving easy gaps.");
                    Assert.AreEqual(0f, p.brickDriftSpeed, $"Score {s} must have NO moving bricks.");
                    Assert.AreEqual(0f, p.disappearingChance, $"Score {s} must have NO disappearing bricks.");
                    Assert.GreaterOrEqual(dm.ComputeReactionWindow(p.speedMultiplier), 0.78f);

                    var gen = new ObstaclePatternGenerator(settings, 42 + s);
                    GateLayout first = gen.Next(p, _curve, playerY: _config.playerStartPosition.y);
                    Assert.AreEqual(_config.firstGateY, first.worldY, 1e-3f, "First gate spawns immediately visible on screen.");
                    Assert.IsTrue(first.smallBrickLower.active, $"Static brick must appear right at Score {s}.");
                    Assert.AreEqual(0f, first.smallBrickLower.driftSpeed);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ScoreProgression_UnlocksMechanicsGraduallyAcrossBands()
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

            // Score 0–5 (Easy): static patterns only
            Assert.IsTrue(HasPattern(3, ObstaclePattern.WideGap));
            Assert.IsTrue(HasPattern(3, ObstaclePattern.OffsetBricks));
            Assert.IsFalse(HasPattern(3, ObstaclePattern.MovingBricks));

            // Score 6–15 (Easy-Medium): stronger alternating short/long patterns, still zero movement
            Assert.IsTrue(HasPattern(10, ObstaclePattern.ShortAndLong));
            Assert.IsFalse(HasPattern(10, ObstaclePattern.MovingBricks));
            Assert.AreEqual(0f, _curve.Evaluate(15).brickDriftSpeed);

            // Score 16–30 (Medium): smooth moving small squares unlocked, no moving bars yet
            Assert.IsTrue(HasPattern(20, ObstaclePattern.MovingBricks));
            Assert.IsFalse(HasPattern(20, ObstaclePattern.NarrowPassages));
            Assert.Greater(_curve.Evaluate(16).brickDriftSpeed, 0f);

            // Score 31–60 (Hard): tighter validated passages + moving horizontal bars unlocked
            Assert.IsTrue(HasPattern(40, ObstaclePattern.NarrowPassages));

            // Score 101+ (Master): dynamic timing enabled
            Assert.IsTrue(_curve.Evaluate(101).allowDynamicTiming);
        }

        [Test]
        public void PatternGenerator_NeverRepeatsSamePatternThreeTimesInARow()
        {
            var settings = ObstaclePatternGenerator.Settings.FromConfig(_config, _curve);
            int[] testScores = { 3, 10, 22, 40, 80, 120 };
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
            DifficultyProfile p25 = _curve.Evaluate(25, _config.playfieldWidth);
            var gen = new ObstaclePatternGenerator(settings, 77);
            GateLayout valid = gen.Next(p25, _curve, playerY: -3.2f);

            Assert.IsTrue(ObstaclePatternValidator.ValidateSurvival(valid, p25, settings, -3.2f, out var ok));
            Assert.AreEqual(ObstaclePatternValidator.Failure.None, ok);

            // Never spawn directly on the player.
            GateLayout onPlayer = valid;
            onPlayer.worldY = 1.0f;
            Assert.IsFalse(ObstaclePatternValidator.ValidateSurvival(onPlayer, p25, settings, playerY: 0.5f, out var fPlayer));
            Assert.AreEqual(ObstaclePatternValidator.Failure.GateTooCloseToPlayer, fPlayer);

            // Never allow moving bricks before Score 16.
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
            DifficultyProfile tooFast = p25;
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
