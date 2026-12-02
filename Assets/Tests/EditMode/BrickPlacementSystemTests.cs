using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace AmazingBricks.Tests.EditMode
{
    /// <summary>
    /// Acceptance tests for the Original Amazing Bricks obstacle placement system:
    /// dark muted purple flat visuals, reference Score 0 layout, every-score uniqueness across
    /// 6 predefined pattern families, Score 0–5 / 6–15 / 16–30 / 31+ difficulty progression,
    /// 7-point mathematical validation + exhaustive BFS reachability, and zero-alloc pooling.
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
        public void Score0_ImmediatelyShowsOpposingHorizontalPairsMultipleSquaresAndSafeStart()
        {
            var gen = new BrickPatternGenerator(_patternConfig, _gameConfig, 42);
            DifficultyProfile p0 = _difficultyConfig.Evaluate(0, _gameConfig.playfieldWidth);
            DifficultyProfile p1 = _difficultyConfig.Evaluate(1, _gameConfig.playfieldWidth);

            BrickFormationData form0 = gen.NextFormation(p0, _gameConfig.playerStartPosition.y);
            BrickFormationData form1 = gen.NextFormation(p1, _gameConfig.playerStartPosition.y);

            // Both Gate 0 and Gate 1 sit inside the initial 9:16 portrait viewport (y in [-5, +5]).
            Assert.Greater(form0.worldY, -5f);
            Assert.Less(form0.worldY, 5f);
            Assert.Greater(form1.worldY, -5f);
            Assert.Less(form1.worldY, 5f);

            // Both horizontal obstacle rows are opposing left + right bricks extending from screen edges.
            Assert.IsTrue(form0.leftRect.active && form0.rightRect.active, "Score 0 row 0 must be an opposing horizontal pair.");
            Assert.IsTrue(form1.leftRect.active && form1.rightRect.active, "Score 0 row 1 must be an opposing horizontal pair.");
            Assert.IsTrue(form0.leftRect.anchorToLeftEdge && form0.rightRect.anchorToRightEdge);
            Assert.IsTrue(form1.leftRect.anchorToLeftEdge && form1.rightRect.anchorToRightEdge);

            // Alternating horizontal opening positions between visible starting pairs.
            Assert.Less(form0.safePassageCenterX, -0.1f, "Score 0 row 0 opens left-of-centre.");
            Assert.Greater(form1.safePassageCenterX, 0.2f, "Score 0 row 1 alternates to right-of-centre.");

            // Multiple small square obstacles visible on screen immediately at different vertical heights.
            int visibleSquaresAtScore0 = 0;
            var squareHeights = new HashSet<int>();
            void CountVisibleSquare(float gateY, in BrickPlacementSlot sq)
            {
                if (!sq.active) return;
                float wy = gateY + sq.localCenter.y;
                if (wy > -4.8f && wy < 4.9f)
                {
                    visibleSquaresAtScore0++;
                    squareHeights.Add(Mathf.RoundToInt(wy * 10f));
                }
            }

            CountVisibleSquare(form0.worldY, form0.squareLower);
            CountVisibleSquare(form0.worldY, form0.squareUpper);
            CountVisibleSquare(form1.worldY, form1.squareLower);
            CountVisibleSquare(form1.worldY, form1.squareUpper);

            Assert.GreaterOrEqual(visibleSquaresAtScore0, 3, "At least 3 small square obstacles must be visible on Score 0 screen.");
            Assert.GreaterOrEqual(squareHeights.Count, 3, "Visible Score 0 squares must sit at distinct vertical heights.");

            // Player starting position has safe clearance below the first horizontal bar.
            float firstBarBottom = form0.worldY - form0.horizontalThickness * 0.5f;
            float playerTop = _gameConfig.playerStartPosition.y + _gameConfig.PlayerCollisionHalfExtent;
            Assert.Greater(firstBarBottom - playerTop, 1.4f, "Player starts in a completely safe open launch area below Gate 0.");
            Assert.AreEqual(0f, form0.squareLower.driftSpeed, "Score 0 squares start calm and static.");
            Assert.AreEqual(0f, form0.leftRect.driftSpeed, "Score 0 horizontal bricks start static.");
        }

        [Test]
        public void BrickPlacement_UsesOriginalDarkMutedPurpleAndPureWhiteBackground()
        {
            Assert.AreEqual(Color.white, _gameConfig.backgroundColor, "Gameplay background must be pure white.");
            Assert.IsTrue(_patternConfig.useFlatMinimalistVisuals, "Gameplay bricks must use original flat minimalist visuals.");

            Color purple = _patternConfig.GetObstacleColor();
            Color.RGBToHSV(purple, out float h, out float s, out float v);
            Assert.GreaterOrEqual(h, 0.68f, "Obstacle hue must stay in the purple range.");
            Assert.LessOrEqual(h, 0.85f, "Obstacle hue must stay in the purple range.");
            Assert.LessOrEqual(s, 0.55f, "Obstacle purple must be muted (not neon).");
            Assert.GreaterOrEqual(v, 0.25f, "Obstacle purple must remain readable.");
            Assert.LessOrEqual(v, 0.55f, "Obstacle purple must be dark muted purple.");

            var gen = new BrickPatternGenerator(_patternConfig, _gameConfig, 17);
            for (int score = 0; score < 40; score++)
            {
                BrickFormationData f = gen.NextFormation(_difficultyConfig.Evaluate(score, _gameConfig.playfieldWidth));
                GateLayout g = BrickPatternGenerator.ToGateLayout(f, _patternConfig);
                Assert.AreEqual(purple, g.color, $"Score {score} horizontal bricks must stay dark muted purple.");
                Assert.AreEqual(purple, g.smallBlueColor, $"Score {score} small squares must stay dark muted purple.");
                Assert.IsTrue(g.useFlatColor, $"Score {score} must render flat sharp-cornered bricks.");
            }
        }

        [Test]
        public void BrickPlacement_RectangularBricksHaveVariedWidthsAndConsistentThickness()
        {
            var gen = new BrickPatternGenerator(_patternConfig, _gameConfig, 42);
            var distinctLeftWidths = new HashSet<int>();
            var distinctRightWidths = new HashSet<int>();

            for (int score = 0; score < 50; score++)
            {
                DifficultyProfile p = _difficultyConfig.Evaluate(score, _gameConfig.playfieldWidth);
                BrickFormationData f = gen.NextFormation(p);

                Assert.AreEqual(_patternConfig.horizontalBrickThickness, f.horizontalThickness, 1e-4f,
                    "All horizontal rectangular bricks keep consistent thickness.");
                Assert.IsTrue(f.leftRect.active && f.rightRect.active,
                    $"Score {score} must maintain opposing left and right bricks with a passage between them.");
                Assert.AreEqual(_patternConfig.horizontalBrickThickness, f.leftRect.size.y, 1e-4f);
                Assert.AreEqual(_patternConfig.horizontalBrickThickness, f.rightRect.size.y, 1e-4f);

                distinctLeftWidths.Add(Mathf.RoundToInt(f.leftRect.size.x * 10f));
                distinctRightWidths.Add(Mathf.RoundToInt(f.rightRect.size.x * 10f));
            }

            Assert.GreaterOrEqual(distinctLeftWidths.Count, 5, "Left horizontal bricks must span varied widths.");
            Assert.GreaterOrEqual(distinctRightWidths.Count, 5, "Right horizontal bricks must span varied widths.");
        }

        [Test]
        public void BrickPlacement_EveryScoreChangesArrangementAndUsesAllSixPatternFamilies()
        {
            var gen = new BrickPatternGenerator(_patternConfig, _gameConfig, 1234);
            var familiesSeen = new HashSet<BrickPatternFamily>();
            var passageBuckets = new HashSet<int>();
            BrickPatternFamily prevFamily = (BrickPatternFamily)(-1);
            int prevSignature = int.MinValue;
            float prevPassageX = 0f;

            for (int score = 0; score < 120; score++)
            {
                DifficultyProfile p = _difficultyConfig.Evaluate(score, _gameConfig.playfieldWidth);
                BrickFormationData f = gen.NextFormation(p);

                if (score > 0)
                {
                    Assert.AreNotEqual(prevFamily, f.patternFamily,
                        $"Score {score} repeated immediately previous pattern family {prevFamily}.");
                    Assert.AreNotEqual(prevSignature, f.signature,
                        $"Score {score} repeated immediately previous arrangement signature.");
                    Assert.GreaterOrEqual(Mathf.Abs(f.safePassageCenterX - prevPassageX), 0.35f,
                        $"Score {score} must visibly shift horizontal opening from Score {score - 1} ({prevPassageX:F2} -> {f.safePassageCenterX:F2}).");
                }

                familiesSeen.Add(f.patternFamily);
                passageBuckets.Add(f.safePassageCenterX < -0.25f ? -1 : (f.safePassageCenterX > 0.25f ? 1 : 0));
                prevFamily = f.patternFamily;
                prevSignature = f.signature;
                prevPassageX = f.safePassageCenterX;
            }

            Assert.AreEqual(6, familiesSeen.Count, "Procedural generator must combine all 6 predefined pattern families.");
            Assert.AreEqual(3, passageBuckets.Count, "Safe passages must alternate across left, center, and right.");
        }

        [Test]
        public void BrickPlacement_SmallSquaresAppearAboveBelowAndBetweenRowsInActiveInterior()
        {
            var gen = new BrickPatternGenerator(_patternConfig, _gameConfig, 77);
            int singleSquareCount = 0;
            int dualSquareCount = 0;
            var squareColumns = new HashSet<int>();

            for (int score = 0; score < 60; score++)
            {
                DifficultyProfile p = _difficultyConfig.Evaluate(score, _gameConfig.playfieldWidth);
                BrickFormationData f = gen.NextFormation(p);

                if (f.ActiveSquareCount == 1) singleSquareCount++;
                if (f.ActiveSquareCount == 2) dualSquareCount++;

                if (f.squareLower.active)
                {
                    Assert.AreEqual(BrickObstacleType.SmallSquare, f.squareLower.type);
                    Assert.Greater(f.squareLower.localCenter.y, f.horizontalThickness * 0.5f);
                    Assert.Less(f.squareLower.localCenter.y, f.verticalSpacing - f.horizontalThickness * 0.5f);
                    squareColumns.Add(f.squareLower.startColumn);
                }

                if (f.squareUpper.active)
                {
                    Assert.AreEqual(BrickObstacleType.SmallSquare, f.squareUpper.type);
                    Assert.Greater(f.squareUpper.localCenter.y, f.squareLower.localCenter.y + _patternConfig.smallSquareSize);
                    squareColumns.Add(f.squareUpper.startColumn);
                }
            }

            Assert.Greater(singleSquareCount, 5, "Single square obstacle formations must appear regularly.");
            Assert.Greater(dualSquareCount, 15, "Two vertically staggered square formations must appear regularly.");
            Assert.GreaterOrEqual(squareColumns.Count, 3, "Small squares must occupy varied horizontal columns.");
        }

        [Test]
        public void BrickPlacement_AllFormationsPass7PointValidationAndExhaustiveBFS([Values(1, 7, 42, 2026)] int seed)
        {
            int[] probeScores = { 0, 3, 6, 12, 16, 25, 31, 55, 95 };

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
                        $"seed={seed} score={score} form={i} family={cur.patternFamily} failed: {err}");

                    if (i <= 12)
                    {
                        bool reachable = PatternValidator.IsReachable(prev, cur, ctx, out int nodes);
                        Assert.IsTrue(reachable,
                            $"Unreachable formation transition: seed={seed} score={score} {prev.patternFamily}->{cur.patternFamily} nodes={nodes}");
                    }

                    prev = cur;
                }

                Assert.AreEqual(0, gen.FallbackCount, $"Expected zero validation fallbacks at score {score}, seed {seed}.");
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

            // 1. Blocked formation.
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
                localCenter = new Vector2(-2.2f, 2.2f), size = new Vector2(0.46f, 0.46f),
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
                localCenter = new Vector2(-2.2f, 2.2f), size = new Vector2(0.46f, 0.46f),
                minLocalX = -2.4f, maxLocalX = -1.8f,
                driftSpeed = 5.0f, driftAmplitude = 0.4f
            };
            Assert.IsFalse(PatternValidator.ValidateFormation(tooFast, ctx, out var eFast));
            Assert.AreEqual(PatternValidator.ValidationError.ObstacleSpeedTooHigh, eFast);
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
