using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace AmazingBricks.Tests.EditMode
{
    /// <summary>
    /// Acceptance tests for the Reference-Accurate Brick Placement System:
    /// BrickPatternConfig, BrickPatternGenerator, BrickFormation, BrickObstacle, BrickMovement,
    /// BrickPoolManager, PatternValidator, and DifficultyManager level progression.
    /// </summary>
    public class BrickPlacementSystemTests
    {
        private GameConfig _gameConfig;
        private DifficultyConfig _difficultyConfig;
        private BrickPatternConfig _patternConfig;

        [SetUp]
        public void SetUp()
        {
            _gameConfig = ScriptableObject.CreateInstance<GameConfig>();
            _difficultyConfig = ScriptableObject.CreateInstance<DifficultyConfig>();
            _patternConfig = ScriptableObject.CreateInstance<BrickPatternConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_gameConfig);
            Object.DestroyImmediate(_difficultyConfig);
            Object.DestroyImmediate(_patternConfig);
        }

        [Test]
        public void BrickPlacement_RectangularBricksHaveVariedWidthsAndConsistentThickness()
        {
            var gen = new BrickPatternGenerator(_patternConfig, _gameConfig, 42);
            var distinctWidths = new HashSet<int>();

            for (int score = 0; score < 40; score++)
            {
                DifficultyProfile p = _difficultyConfig.Evaluate(score, _gameConfig.playfieldWidth);
                BrickFormationData f = gen.NextFormation(p);

                Assert.AreEqual(_patternConfig.horizontalBrickThickness, f.horizontalThickness, 1e-4f,
                    "All horizontal rectangular bricks keep consistent clean thickness.");
                if (f.leftRect.active)
                {
                    Assert.AreEqual(_patternConfig.horizontalBrickThickness, f.leftRect.size.y, 1e-4f);
                    distinctWidths.Add(Mathf.RoundToInt(f.leftRect.size.x * 10f));
                }
                if (f.rightRect.active)
                {
                    Assert.AreEqual(_patternConfig.horizontalBrickThickness, f.rightRect.size.y, 1e-4f);
                    distinctWidths.Add(Mathf.RoundToInt(f.rightRect.size.x * 10f));
                }
                if (f.centerRect.active)
                {
                    Assert.AreEqual(_patternConfig.horizontalBrickThickness, f.centerRect.size.y, 1e-4f);
                    distinctWidths.Add(Mathf.RoundToInt(f.centerRect.size.x * 10f));
                }
            }

            Assert.GreaterOrEqual(distinctWidths.Count, 5, "Horizontal rectangular bricks must span multiple varied widths.");
        }

        [Test]
        public void BrickPlacement_SmallSquaresAppearBetweenFormationsAtVariedPositions()
        {
            var gen = new BrickPatternGenerator(_patternConfig, _gameConfig, 77);
            var squareColumns = new HashSet<int>();
            int level1Squares = 0;
            int level2PlusSquares = 0;
            int level7PlusDualSquares = 0;

            for (int score = 0; score < 35; score++)
            {
                DifficultyProfile p = _difficultyConfig.Evaluate(score, _gameConfig.playfieldWidth);
                BrickFormationData f = gen.NextFormation(p);

                if (f.level == 1)
                {
                    level1Squares += f.ActiveSquareCount;
                }
                else
                {
                    level2PlusSquares += f.ActiveSquareCount;
                    if (f.level >= 7 && f.ActiveSquareCount >= 2) level7PlusDualSquares++;
                }

                if (f.squareLower.active)
                {
                    Assert.AreEqual(BrickObstacleType.SmallSquare, f.squareLower.type);
                    Assert.Greater(f.squareLower.localCenter.y, f.horizontalThickness * 0.5f, "Square must sit between horizontal formations.");
                    Assert.Less(f.squareLower.localCenter.y, f.verticalSpacing - f.horizontalThickness * 0.5f, "Square must sit below next formation.");
                    squareColumns.Add(f.squareLower.startColumn);
                }

                if (f.squareUpper.active)
                {
                    Assert.AreEqual(BrickObstacleType.SmallSquare, f.squareUpper.type);
                    squareColumns.Add(f.squareUpper.startColumn);
                }
            }

            Assert.AreEqual(0, level1Squares, "Level 1 keeps simple staggered horizontal formations with large gaps.");
            Assert.Greater(level2PlusSquares, 10, "Level 2+ introduces compact small square obstacles between formations.");
            Assert.Greater(level7PlusDualSquares, 0, "Level 7–10+ combines horizontal formations with multiple square obstacles.");
            Assert.GreaterOrEqual(squareColumns.Count, 3, "Small squares must occupy varied horizontal grid columns.");
        }

        [Test]
        public void BrickPlacement_FormationsAreStaggeredAndNeverIdenticalOrUniform()
        {
            var gen = new BrickPatternGenerator(_patternConfig, _gameConfig, 1234);
            var stylesSeen = new HashSet<BrickFormationStyle>();
            var passageBuckets = new HashSet<int>();
            BrickFormationStyle prevStyle = (BrickFormationStyle)(-1);

            for (int score = 0; score < 80; score++)
            {
                DifficultyProfile p = _difficultyConfig.Evaluate(score, _gameConfig.playfieldWidth);
                BrickFormationData f = gen.NextFormation(p);

                Assert.Greater(f.ActiveHorizontalCount, 0, "Every formation contains at least one horizontal rectangular brick.");
                if (score > 0)
                {
                    Assert.AreNotEqual(prevStyle, f.style, $"Formation {score} must stagger style rather than repeating {prevStyle}.");
                }

                stylesSeen.Add(f.style);
                passageBuckets.Add(Mathf.RoundToInt(f.safePassageCenterX));
                prevStyle = f.style;
            }

            Assert.IsTrue(stylesSeen.Contains(BrickFormationStyle.LeftHorizontal), "Uses left-positioned horizontal bricks.");
            Assert.IsTrue(stylesSeen.Contains(BrickFormationStyle.RightHorizontal), "Uses right-positioned horizontal bricks.");
            Assert.IsTrue(stylesSeen.Contains(BrickFormationStyle.CenterHorizontal), "Uses center-positioned horizontal bricks.");
            Assert.IsTrue(stylesSeen.Contains(BrickFormationStyle.SplitAsymmetric), "Uses alternating asymmetric splits.");
            Assert.GreaterOrEqual(passageBuckets.Count, 3, "Safe passages stagger across left, center, and right.");
        }

        [Test]
        public void BrickPlacement_AllFormationsPass7PointValidationAndExhaustiveBFS([Values(1, 7, 42, 2026)] int seed)
        {
            int[] probeScores = { 0, 5, 11, 20, 35, 65, 110 };

            foreach (int score in probeScores)
            {
                var gen = new BrickPatternGenerator(_patternConfig, _gameConfig, seed + score);
                DifficultyProfile p = _difficultyConfig.Evaluate(score, _gameConfig.playfieldWidth);
                var ctx = PatternValidator.ValidationContext.Create(_gameConfig, _patternConfig, p.speedMultiplier);

                BrickFormationData prev = gen.NextFormation(p);
                Assert.IsTrue(PatternValidator.ValidateFormation(prev, ctx, out var err0),
                    $"seed={seed} score={score} form=0 failed: {err0}");

                for (int i = 1; i <= 25; i++)
                {
                    BrickFormationData cur = gen.NextFormation(p);
                    Assert.IsTrue(PatternValidator.ValidateFormation(cur, ctx, out var err),
                        $"seed={seed} score={score} form={i} style={cur.style} failed: {err}");

                    if (i <= 12)
                    {
                        bool reachable = PatternValidator.IsReachable(prev, cur, ctx, out int nodes);
                        Assert.IsTrue(reachable,
                            $"Unreachable formation transition: seed={seed} score={score} {prev.style}->{cur.style} nodes={nodes}");
                    }

                    prev = cur;
                }

                Assert.LessOrEqual(gen.FallbackCount, 2, $"Too many fallbacks ({gen.FallbackCount}) at score {score}.");
            }
        }

        [Test]
        public void PatternValidator_RejectsBlockedNarrowOverlappingAndTooFastFormations()
        {
            var gen = new BrickPatternGenerator(_patternConfig, _gameConfig, 99);
            DifficultyProfile p = _difficultyConfig.Evaluate(15, _gameConfig.playfieldWidth);
            var ctx = PatternValidator.ValidationContext.Create(_gameConfig, _patternConfig, p.speedMultiplier);
            BrickFormationData valid = gen.NextFormation(p);
            Assert.IsTrue(PatternValidator.ValidateFormation(valid, ctx, out var ok));
            Assert.AreEqual(PatternValidator.ValidationError.None, ok);

            // 1. Blocked formation (center brick placed right over the passage center).
            BrickFormationData blocked = valid;
            blocked.centerRect = new BrickPlacementSlot
            {
                active = true,
                type = BrickObstacleType.HorizontalRectangle,
                localCenter = new Vector2(valid.safePassageCenterX, 0f),
                size = new Vector2(1.4f, valid.horizontalThickness),
                minLocalX = valid.safePassageCenterX,
                maxLocalX = valid.safePassageCenterX
            };
            Assert.IsFalse(PatternValidator.ValidateFormation(blocked, ctx, out var eBlocked));
            Assert.AreEqual(PatternValidator.ValidationError.FormationBlocked, eBlocked);

            // 2. Narrow passage.
            BrickFormationData narrow = valid;
            narrow.safePassageWidth = 0.7f;
            Assert.IsFalse(PatternValidator.ValidateFormation(narrow, ctx, out var eNarrow));
            Assert.AreEqual(PatternValidator.ValidationError.PassageTooNarrow, eNarrow);

            // 3. Collision overlap between two bricks.
            BrickFormationData overlap = valid;
            overlap.squareLower = new BrickPlacementSlot
            {
                active = true, type = BrickObstacleType.SmallSquare,
                localCenter = new Vector2(-2.2f, 2.2f), size = new Vector2(0.42f, 0.42f),
                minLocalX = -2.2f, maxLocalX = -2.2f
            };
            overlap.squareUpper = overlap.squareLower;
            Assert.IsFalse(PatternValidator.ValidateFormation(overlap, ctx, out var eOverlap));
            Assert.AreEqual(PatternValidator.ValidationError.BrickOverlap, eOverlap);

            // 4. Excessive obstacle speed.
            BrickFormationData tooFast = valid;
            tooFast.squareLower = new BrickPlacementSlot
            {
                active = true, type = BrickObstacleType.SmallSquare,
                localCenter = new Vector2(-2.2f, 2.2f), size = new Vector2(0.42f, 0.42f),
                minLocalX = -2.4f, maxLocalX = -1.8f,
                driftSpeed = 5.0f, driftAmplitude = 0.4f
            };
            Assert.IsFalse(PatternValidator.ValidateFormation(tooFast, ctx, out var eFast));
            Assert.AreEqual(PatternValidator.ValidationError.ObstacleSpeedTooHigh, eFast);
        }

        [Test]
        public void BrickPlacement_UsesPastelBluePurpleMintPaletteAndPureWhiteBackground()
        {
            Assert.AreEqual(Color.white, _gameConfig.backgroundColor, "Gameplay background must be pure white.");

            var gen = new BrickPatternGenerator(_patternConfig, _gameConfig, 17);
            var themes = new HashSet<int>();
            for (int i = 0; i < 12; i++)
            {
                BrickFormationData f = gen.NextFormation(_difficultyConfig.Evaluate(i, _gameConfig.playfieldWidth));
                themes.Add(f.themeIndex);
            }

            Assert.IsTrue(themes.Contains(0), "Uses pastel purple theme.");
            Assert.IsTrue(themes.Contains(1), "Uses pastel mint theme.");
            Assert.IsTrue(themes.Contains(2), "Uses pastel blue theme.");
        }

        [Test]
        public void BrickPoolManager_PrewarmsAcquiresFreezesAndRecyclesWithoutRuntimeAllocations()
        {
            GameObject root = new GameObject("PoolManagerTest");
            try
            {
                BrickPoolManager pool = root.AddComponent<BrickPoolManager>();
                pool.Initialize(null, null, root.transform, prewarmCount: 6);
                Assert.AreEqual(6, pool.TotalCreated);
                Assert.AreEqual(6, pool.PooledCount);

                var gen = new BrickPatternGenerator(_patternConfig, _gameConfig, 55);
                var active = new List<BrickFormation>();
                for (int i = 0; i < 6; i++)
                {
                    BrickFormationData data = gen.NextFormation(_difficultyConfig.Evaluate(i * 4, _gameConfig.playfieldWidth));
                    BrickFormation inst = pool.Acquire(data, _patternConfig);
                    Assert.IsTrue(inst.gameObject.activeSelf);
                    Assert.AreEqual(data.formationId, inst.FormationId);
                    active.Add(inst);
                }

                Assert.AreEqual(6, pool.TotalCreated, "No extra GameObjects instantiated while pool has capacity.");
                Assert.AreEqual(0, pool.PooledCount);

                foreach (BrickFormation inst in active)
                {
                    inst.FreezeAll();
                    pool.Release(inst);
                    Assert.IsFalse(inst.gameObject.activeSelf);
                }

                Assert.AreEqual(6, pool.PooledCount);
                Assert.AreEqual(6, pool.TotalCreated);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
