using System;
using UnityEngine;

namespace AmazingBricks
{
    /// <summary>
    /// Score-Based Procedural Obstacle Generator (pure C#, zero per-gate heap allocations).
    /// <list type="bullet">
    /// <item>Every score (<c>0 → 1 → 2 → ... → 100 → 101+</c>) produces a distinct brick arrangement.</item>
    /// <item>Scores 0–10 (Easy) and 11–20 (Easy to Normal) deliver 21 curated unique opening arrangements
    /// (large center gap, shifted gaps, short/long bars, vertically offset bars, small square obstacles,
    /// blue square obstacles, and 3-section dual-gap gates).</item>
    /// <item>Scores 21+ continuously generate unique procedural combinations (moving small squares at 21+,
    /// moving horizontal bars &amp; narrower passages at 41+, disappearing &amp; moving+static combos at 61+,
    /// dynamic dual-harmonic Master patterns at 101+).</item>
    /// <item>Strictly never repeats the immediately previous arrangement signature or archetype, and validates
    /// every candidate with <see cref="ObstaclePatternValidator.ValidateSurvival"/>.</item>
    /// </list>
    /// </summary>
    public sealed class ObstaclePatternGenerator
    {
        [Serializable]
        public struct Settings
        {
            public float playfieldHalfWidth;
            public float barHeight;
            public float brickSize;
            public float brickColliderInset;
            public float minSideBarWidth;
            public float playerHalfExtent;
            public float corridorTolerance;
            public float maxPathSlope;
            public float firstGateY;
            public float minSpawnClearanceAbovePlayer;
            public int gatesPerColorTheme;
            public int onboardingOpenGates;
            public float maxBrickLinearSpeed;
            public float minReactionTime;
            public float visibleAbovePlayer;
            public float fastTapInterval;
            public float jumpHorizontal;
            public float jumpVertical;
            public float gravity;
            public float maxFallSpeed;

            public float CorridorHalfWidth => playerHalfExtent + corridorTolerance;
            public JumpKinematics BaseKinematics => new JumpKinematics(jumpHorizontal, jumpVertical, gravity, maxFallSpeed, 1f);
            public JumpKinematics KinematicsAt(float speedMultiplier) =>
                new JumpKinematics(jumpHorizontal, jumpVertical, gravity, maxFallSpeed, speedMultiplier);

            public static Settings FromConfig(GameConfig config, DifficultyConfig difficulty = null)
            {
                JumpKinematics k = JumpKinematics.FromConfig(config, 1f);
                float ortho = config != null ? config.baseOrthographicSize : 5f;
                float offset = config != null ? config.cameraFollowOffsetY : 1.4f;
                float playerHalf = config != null ? config.PlayerCollisionHalfExtent : 0.232f;

                return new Settings
                {
                    jumpHorizontal = k.horizontalSpeed,
                    jumpVertical = k.verticalSpeed,
                    gravity = k.gravity,
                    maxFallSpeed = k.maxFallSpeed,
                    playfieldHalfWidth = config != null ? config.PlayfieldHalfWidth : 2.8125f,
                    barHeight = config != null ? config.gateBarHeight : 0.62f,
                    brickSize = config != null ? config.smallBrickSize : 0.46f,
                    brickColliderInset = config != null ? config.brickColliderInset : 0.04f,
                    minSideBarWidth = config != null ? config.minSideBarWidth : 0.48f,
                    playerHalfExtent = playerHalf,
                    corridorTolerance = config != null ? config.corridorTolerance : 0.52f,
                    maxPathSlope = config != null ? config.maxPathSlope : 0.68f,
                    firstGateY = config != null ? config.firstGateY : 2.05f,
                    minSpawnClearanceAbovePlayer = config != null ? config.minSpawnClearanceAbovePlayer : 2.25f,
                    gatesPerColorTheme = config != null ? Mathf.Max(1, config.gatesPerColorTheme) : 2,
                    onboardingOpenGates = config != null ? config.onboardingOpenGates : 0,
                    maxBrickLinearSpeed = difficulty != null ? difficulty.maxBrickLinearSpeed : 0.90f,
                    minReactionTime = config != null ? config.minReactionTime : 0.52f,
                    visibleAbovePlayer = ortho + offset - playerHalf,
                    fastTapInterval = config != null ? config.fastTapInterval : 0.12f
                };
            }
        }

        private enum ProceduralArchetype
        {
            VariedLengths = 0,          // Score 21+
            OffsetBars = 1,             // Score 21+
            ThreeSectionDualGap = 2,    // Score 21+
            MovingSquareSingle = 3,     // Score 21+
            AlternatingStagger = 4,     // Score 21+
            VariedSpacingMulti = 5,     // Score 21+
            MovingHorizontalBars = 6,   // Score 41+
            NarrowFlankingPassages = 7, // Score 41+
            DualMovingSquares = 8,      // Score 41+
            MovingStaticCombo = 9,      // Score 61+
            DisappearingPassages = 10,  // Score 61+
            MasterDynamicComplex = 11   // Score 101+
        }

        private static readonly string[] CuratedNames =
        {
            "Two Horizontal Bricks · Large Center Gap",
            "Two Bricks · Slightly Shifted",
            "One Long & One Short Brick",
            "Vertically Offset Bricks",
            "Wide Gap + Small Square",
            "Two Short Horizontal Bricks",
            "Left Brick Longer · Right Shorter",
            "Right Brick Longer · Left Shorter",
            "Varied Vertical Distance",
            "Three Small Brick Sections",
            "Two Large Bricks · Narrower Gap",
            "Offset Horizontal Bricks",
            "Long Left · Short Right Brick",
            "Short Left · Long Right Brick",
            "Three Separated Brick Sections",
            "Two Bricks + Small Blue Square",
            "Narrower Central Gap",
            "Varied Height & Position Combo",
            "Asymmetric Brick Arrangement",
            "Different Lengths & Gaps",
            "Three-Section Obstacle Pattern"
        };

        private static readonly string[] ProceduralNames =
        {
            "Varied Brick Lengths",
            "Vertically Offset Bars",
            "Three-Section Dual Passages",
            "Moving Square Obstacle",
            "Alternating Staggered Sequence",
            "Varied Spacing Multi-Obstacle",
            "Moving Horizontal Bricks",
            "Narrow Flanking Passages",
            "Multiple Moving Squares",
            "Moving & Static Combination",
            "Moving & Disappearing Bricks",
            "Master Dynamic Complex"
        };

        private readonly Settings _settings;
        private System.Random _rng;
        private int _seed;
        private int _gateIndex;
        private int _nextGateId = 1;
        private float _nextY;
        private float _pendingGapCenter;
        private bool _hasPendingGap;
        private int _lastSide;
        private ObstaclePattern _lastPattern = (ObstaclePattern)(-1);
        private int _samePatternStreak;
        private int _lastArchetype = -1;
        private int _lastSignature = -1;

        public int GateIndex => _gateIndex;
        public float NextGateY => _nextY;
        public int FallbackCount { get; private set; }
        public Settings CurrentSettings => _settings;
        public int Seed => _seed;

        public ObstaclePatternGenerator(Settings settings, int seed)
        {
            _settings = settings;
            Reset(seed);
        }

        public void Reset(int seed)
        {
            _seed = seed;
            _rng = new System.Random(seed);
            _gateIndex = 0;
            _nextY = _settings.firstGateY;
            _hasPendingGap = false;
            _lastSide = 0;
            _lastPattern = (ObstaclePattern)(-1);
            _samePatternStreak = 0;
            _lastArchetype = -1;
            _lastSignature = -1;
            FallbackCount = 0;
        }

        public GateLayout Next(in DifficultyProfile profile, DifficultyConfig difficulty, float playerY = float.NegativeInfinity)
        {
            if (!float.IsNegativeInfinity(playerY))
            {
                float minAllowedY = playerY + _settings.minSpawnClearanceAbovePlayer;
                if (_nextY < minAllowedY) _nextY = minAllowedY;
            }

            GateLayout layout;
            if (profile.score <= 20)
            {
                int slot = ResolveCuratedSlot(profile.score);
                layout = BuildCuratedLayout(slot, profile);
            }
            else
            {
                layout = BuildProceduralLayout(profile);
            }

            layout.arrangementSignature = ComputeSignature(layout, _lastArchetype);

            // Strict Rule 2: never repeat the immediately previous arrangement signature.
            if (layout.arrangementSignature == _lastSignature)
            {
                MutateToBreakSignature(ref layout, profile);
                layout.arrangementSignature = ComputeSignature(layout, _lastArchetype);
            }

            if (!ObstaclePatternValidator.ValidateSurvival(layout, profile, _settings, playerY, out _))
            {
                FallbackCount++;
                layout.hasCenterBar = false;
                layout.centerBarWidth = 0f;
                layout.leftBarOffsetY = 0f;
                layout.rightBarOffsetY = 0f;
                layout.leftBarHeight = _settings.barHeight;
                layout.rightBarHeight = _settings.barHeight;
                layout.barHeight = _settings.barHeight;
                layout.barDriftSpeed = 0f;
                layout.barDriftAmplitude = 0f;
                layout.gapWidth = Mathf.Max(layout.gapWidth, profile.gapWidth);
                layout.gapCenterX = ClampGapCenter(layout.gapCenterX, layout.gapWidth);
                layout.pattern = ObstaclePattern.WideGap;
                layout.smallBrickLower = default;
                layout.smallBrickUpper = default;
                layout.arrangementSignature = ComputeSignature(layout, -2 - (_gateIndex & 7));
            }

            if (layout.pattern == _lastPattern) _samePatternStreak++;
            else { _lastPattern = layout.pattern; _samePatternStreak = 1; }
            _lastSignature = layout.arrangementSignature;

            _nextY += layout.segmentHeight;
            _gateIndex++;
            return layout;
        }

        // ================================================================== Score 0–20 Curated Patterns

        private int ResolveCuratedSlot(int score)
        {
            // Normal progression (score == gateIndex): exact curated Score 0..20 table.
            if (score <= 10)
            {
                if (_gateIndex <= 10 && score == _gateIndex) return _gateIndex;
                // Fixed-score stress/test mode: cycle all 11 Score 0–10 patterns without repeating.
                int slot = (_gateIndex + score) % 11;
                if (slot == _lastArchetype) slot = (slot + 1) % 11;
                return slot;
            }
            else
            {
                if (_gateIndex >= 11 && _gateIndex <= 20 && score == _gateIndex) return _gateIndex;
                // Fixed-score stress/test mode for Score 11–20: cycle all 10 Score 11–20 patterns.
                int offset = (_gateIndex + score) % 10;
                int slot = 11 + offset;
                if (slot == _lastArchetype) slot = 11 + ((offset + 1) % 10);
                return slot;
            }
        }

        private GateLayout BuildCuratedLayout(int slot, in DifficultyProfile profile)
        {
            _lastArchetype = slot;
            float baseGap = profile.gapWidth;
            float baseSpacing = profile.gateSpacing;
            float baseH = _settings.barHeight;

            float gap = baseGap;
            float spacing = baseSpacing;
            float gapCenter = 0f;
            float leftH = baseH;
            float rightH = baseH;
            float leftOffY = 0f;
            float rightOffY = 0f;
            bool threeSection = false;
            int threeSectionPrimarySide = -1;
            ObstaclePattern family = ObstaclePattern.WideGap;
            int smallBrickMode = 1; // 1 = single tucked, 2 = single prominent, 3 = staggered pair
            bool forceBlue = slot >= 11 && (slot == 11 || slot == 12 || slot == 13 || slot == 14 || slot == 15 || slot == 17 || slot == 18 || slot == 19 || slot == 20);
            int preferredBrickSide = 0;

            float m = MaxGapCenter(baseGap);

            switch (slot)
            {
                // ---- Score 0–10 (Easy) ----
                case 0: // Two horizontal bricks, large center gap
                    gapCenter = 0f;
                    family = ObstaclePattern.WideGap;
                    preferredBrickSide = 1;
                    break;
                case 1: // Two bricks, slightly different positions
                    gapCenter = m * 0.65f;
                    family = ObstaclePattern.OffsetBricks;
                    preferredBrickSide = -1;
                    break;
                case 2: // One long brick and one short brick
                    gapCenter = -m * 0.90f;
                    family = ObstaclePattern.WideGap;
                    preferredBrickSide = 1;
                    break;
                case 3: // Two bricks with vertically offset positions
                    gapCenter = m * 0.45f;
                    leftOffY = 0.25f;
                    rightOffY = -0.25f;
                    family = ObstaclePattern.OffsetBricks;
                    preferredBrickSide = -1;
                    break;
                case 4: // Wide gap with a small square obstacle
                    gap = Mathf.Min(4.05f, baseGap + 0.18f);
                    gapCenter = -MaxGapCenter(gap) * 0.35f;
                    family = ObstaclePattern.WideGap;
                    smallBrickMode = 2;
                    preferredBrickSide = 1;
                    break;
                case 5: // Two short horizontal bricks (extra-wide welcoming gap)
                    gap = Mathf.Min(4.24f, baseGap + 0.36f);
                    gapCenter = 0.08f;
                    family = ObstaclePattern.OffsetBricks;
                    preferredBrickSide = -1;
                    break;
                case 6: // Left brick longer, right brick shorter
                    gapCenter = m * 0.92f;
                    rightH = 0.54f;
                    family = ObstaclePattern.WideGap;
                    preferredBrickSide = -1;
                    break;
                case 7: // Right brick longer, left brick shorter
                    gapCenter = -m * 0.92f;
                    leftH = 0.54f;
                    family = ObstaclePattern.OffsetBricks;
                    preferredBrickSide = 1;
                    break;
                case 8: // Two bricks with a different vertical distance
                    spacing = baseSpacing + 0.48f;
                    gapCenter = m * 0.35f;
                    leftOffY = -0.20f;
                    rightOffY = 0.20f;
                    family = ObstaclePattern.WideGap;
                    preferredBrickSide = -1;
                    break;
                case 9: // Three small brick sections with generous safe gaps (beginner-friendly)
                    threeSection = true;
                    threeSectionPrimarySide = -1;
                    gap = 2.75f;
                    gapCenter = -0.95f;
                    family = ObstaclePattern.OffsetBricks;
                    preferredBrickSide = 1;
                    break;
                case 10: // Two large bricks with a slightly narrower gap
                    gap = Mathf.Max(2.90f, baseGap * 0.92f);
                    gapCenter = 0f;
                    leftH = 0.64f;
                    rightH = 0.64f;
                    family = ObstaclePattern.WideGap;
                    preferredBrickSide = 1;
                    break;

                // ---- Score 11–20 (Easy to Normal) ----
                case 11: // Offset horizontal bricks
                    gapCenter = m * 0.45f;
                    leftOffY = -0.28f;
                    rightOffY = 0.28f;
                    family = ObstaclePattern.OffsetBricks;
                    preferredBrickSide = -1;
                    break;
                case 12: // Long left brick, short right brick
                    gapCenter = m * 0.94f;
                    family = ObstaclePattern.ShortAndLong;
                    preferredBrickSide = -1;
                    break;
                case 13: // Short left brick, long right brick
                    gapCenter = -m * 0.94f;
                    family = ObstaclePattern.OffsetBricks;
                    preferredBrickSide = 1;
                    break;
                case 14: // Three separated brick sections
                    threeSection = true;
                    threeSectionPrimarySide = 1;
                    gap = 2.65f;
                    gapCenter = 0.98f;
                    family = ObstaclePattern.ShortAndLong;
                    preferredBrickSide = -1;
                    break;
                case 15: // Two bricks and one small square
                    gapCenter = -m * 0.28f;
                    family = ObstaclePattern.WideGap;
                    smallBrickMode = 2;
                    preferredBrickSide = 1;
                    break;
                case 16: // Narrower central gap
                    gap = Mathf.Max(2.75f, baseGap * 0.90f);
                    gapCenter = 0f;
                    leftH = 0.63f;
                    rightH = 0.63f;
                    family = ObstaclePattern.OffsetBricks;
                    preferredBrickSide = -1;
                    break;
                case 17: // Different height and position combinations
                    gapCenter = m * 0.55f;
                    leftH = 0.46f;
                    rightH = 0.62f;
                    leftOffY = 0.26f;
                    rightOffY = -0.24f;
                    family = ObstaclePattern.ShortAndLong;
                    preferredBrickSide = -1;
                    break;
                case 18: // Asymmetric brick arrangement
                    gapCenter = -m * 0.88f;
                    family = ObstaclePattern.OffsetBricks;
                    smallBrickMode = 3;
                    preferredBrickSide = 1;
                    break;
                case 19: // Two bricks with different lengths and gaps
                    gap = Mathf.Max(2.70f, baseGap * 0.93f);
                    gapCenter = MaxGapCenter(gap) * 0.88f;
                    spacing = Mathf.Max(4.50f, baseSpacing - 0.24f);
                    leftH = 0.62f;
                    rightH = 0.48f;
                    family = ObstaclePattern.WideGap;
                    preferredBrickSide = -1;
                    break;
                case 20: // Three-section obstacle pattern
                default:
                    threeSection = true;
                    threeSectionPrimarySide = -1;
                    gap = 2.62f;
                    gapCenter = -0.98f;
                    family = ObstaclePattern.ShortAndLong;
                    preferredBrickSide = 1;
                    break;
            }

            // Follow the previous gate's predicted corridor target when present so consecutive corridors stay exact.
            if (_hasPendingGap && _gateIndex > 0)
            {
                gapCenter = ClampGapCenter(_pendingGapCenter, gap);
            }
            else
            {
                gapCenter = ClampGapCenter(gapCenter, gap);
            }
            float nextGap = PredictNextCuratedGap(slot, gap, spacing, gapCenter);
            _pendingGapCenter = nextGap;
            _hasPendingGap = true;
            _lastSide = gapCenter > 0.15f ? 1 : (gapCenter < -0.15f ? -1 : 0);

            GateLayout layout = new GateLayout
            {
                gateId = _nextGateId++,
                gateIndex = _gateIndex,
                patternIndex = _gateIndex,
                arrangementName = CuratedNames[Mathf.Clamp(slot, 0, CuratedNames.Length - 1)],
                worldY = _nextY,
                playfieldHalfWidth = _settings.playfieldHalfWidth,
                gapCenterX = gapCenter,
                gapWidth = gap,
                barHeight = Mathf.Max(leftH, rightH),
                leftBarHeight = leftH,
                rightBarHeight = rightH,
                leftBarOffsetY = leftOffY,
                rightBarOffsetY = rightOffY,
                segmentHeight = spacing,
                nextGapCenterX = nextGap,
                themeIndex = (_gateIndex / Mathf.Max(1, _settings.gatesPerColorTheme)) % 2,
                pattern = family,
                stage = profile.stage,
                level = profile.score,
                tier = profile.tier,
                colliderInset = _settings.brickColliderInset
            };

            if (threeSection)
            {
                ApplyThreeSectionCenterBar(ref layout, threeSectionPrimarySide, slot == 9 ? 0.46f : 0.52f);
            }

            PlaceCuratedBricks(ref layout, profile, smallBrickMode, preferredBrickSide, forceBlue);
            return layout;
        }

        private float PredictNextCuratedGap(int currentSlot, float gap, float spacing, float currentGapCenter)
        {
            float m = MaxGapCenter(gap);
            float maxShift = _settings.maxPathSlope * spacing;
            float nextTarget;
            switch (currentSlot + 1)
            {
                case 1: nextTarget = m * 0.65f; break;
                case 2: nextTarget = -m * 0.90f; break;
                case 3: nextTarget = m * 0.45f; break;
                case 4: nextTarget = -m * 0.35f; break;
                case 5: nextTarget = 0.08f; break;
                case 6: nextTarget = m * 0.92f; break;
                case 7: nextTarget = -m * 0.92f; break;
                case 8: nextTarget = m * 0.35f; break;
                case 9: nextTarget = -0.95f; break;
                case 10: nextTarget = 0f; break;
                case 11: nextTarget = m * 0.45f; break;
                case 12: nextTarget = m * 0.94f; break;
                case 13: nextTarget = -m * 0.94f; break;
                case 14: nextTarget = 0.98f; break;
                case 15: nextTarget = -m * 0.28f; break;
                case 16: nextTarget = 0f; break;
                case 17: nextTarget = m * 0.55f; break;
                case 18: nextTarget = -m * 0.88f; break;
                case 19: nextTarget = m * 0.88f; break;
                case 20: nextTarget = -0.98f; break;
                default: nextTarget = currentGapCenter >= 0f ? -m * 0.45f : m * 0.45f; break;
            }

            float clampedShift = Mathf.Clamp(nextTarget, currentGapCenter - maxShift, currentGapCenter + maxShift);
            return Mathf.Clamp(clampedShift, -_settings.playfieldHalfWidth + 1.1f, _settings.playfieldHalfWidth - 1.1f);
        }

        private void PlaceCuratedBricks(ref GateLayout layout, in DifficultyProfile profile, int mode, int preferredSide, bool forceBlue)
        {
            if (_gateIndex < _settings.onboardingOpenGates) return;

            float b = _settings.brickSize;
            float barTop = Mathf.Max(layout.barHeight * 0.5f, layout.MaxBarTopOffset);
            float freeBottom = barTop;
            float freeTop = layout.segmentHeight - Mathf.Max(barTop, 0.36f);
            float equalGap = (freeTop - freeBottom - 2f * b) / 3f;
            float rowA = freeBottom + equalGap + b * 0.5f;
            float rowB = freeTop - equalGap - b * 0.5f;
            float rowMid = (freeBottom + freeTop) * 0.5f;

            int side = preferredSide != 0 ? preferredSide : PreferredSide(layout, rowMid);
            if (mode == 3)
            {
                layout.smallBrickLower = BuildBrick(layout, profile, rowA, side, false, 0f, 0f, 0f, false, false, forceBlue);
                layout.smallBrickUpper = BuildBrick(layout, profile, rowB, -side, false, 0f, 0f, 0f, false, false, false);
            }
            else
            {
                float y = mode == 2 ? rowMid : (side > 0 ? rowMid : Mathf.Lerp(rowA, rowMid, 0.5f));
                layout.smallBrickLower = BuildBrick(layout, profile, y, side, false, 0f, 0f, 0f, false, false, forceBlue);
            }
        }

        // ================================================================== Score 21+ Procedural Score-by-Score

        private GateLayout BuildProceduralLayout(in DifficultyProfile profile)
        {
            ProceduralArchetype archetype = ChooseProceduralArchetype(profile);
            _lastArchetype = 100 + (int)archetype;

            float gap = profile.gapWidth;
            float spacing = profile.gateSpacing;
            float baseH = _settings.barHeight;
            float leftH = baseH;
            float rightH = baseH;
            float leftOffY = 0f;
            float rightOffY = 0f;
            bool threeSection = false;
            float barDriftSpeed = 0f;
            float barDriftAmp = 0f;
            ObstaclePattern family = MapArchetypeToFamily(archetype);

            // Vary spacing & bar heights gently per score so consecutive gates feel fresh and rhythmic.
            if ((profile.unlockedMechanics & ObstacleMechanicFlags.VariedHeights) != 0)
            {
                float hVar = Mathf.Clamp01(profile.heightVariationAmount);
                leftH = Mathf.Clamp(baseH + Range(-0.08f, 0.14f) * hVar, 0.42f, 0.64f);
                rightH = Mathf.Clamp(baseH + Range(-0.08f, 0.14f) * hVar, 0.42f, 0.64f);
            }

            if (archetype == ProceduralArchetype.VariedSpacingMulti)
            {
                spacing = Mathf.Clamp(spacing + (Next01() < 0.5f ? -0.22f : 0.36f), 4.45f, 5.45f);
            }
            else if (archetype == ProceduralArchetype.OffsetBars || archetype == ProceduralArchetype.MasterDynamicComplex)
            {
                float sign = (_gateIndex % 2 == 0) ? 1f : -1f;
                float maxOff = archetype == ProceduralArchetype.MasterDynamicComplex ? 0.16f : 0.24f;
                leftOffY = sign * Range(0.12f, maxOff);
                rightOffY = -sign * Range(0.12f, maxOff);
            }
            else if (archetype == ProceduralArchetype.ThreeSectionDualGap)
            {
                threeSection = true;
                gap = Mathf.Clamp(gap, 2.10f, 2.34f);
            }

            // Moving horizontal gate bars (unlocked Score 41+ Hard).
            bool allowMovingBars = (profile.unlockedMechanics & ObstacleMechanicFlags.MovingHorizontalBars) != 0;
            bool wantsMovingBars = allowMovingBars &&
                (archetype == ProceduralArchetype.MovingHorizontalBars ||
                 archetype == ProceduralArchetype.MovingStaticCombo ||
                 (archetype == ProceduralArchetype.MasterDynamicComplex && Next01() < 0.55f));
            if (wantsMovingBars && !threeSection)
            {
                JumpKinematics k = _settings.BaseKinematics;
                float crossDx = k.HorizontalTravelThroughBand(Mathf.Max(leftH, rightH) + 2f * _settings.playerHalfExtent);
                float minRequiredGap = Mathf.Min(2f * _settings.playerHalfExtent + crossDx, 2f * _settings.CorridorHalfWidth)
                                       + ObstaclePatternValidator.SafetyMargin + 0.16f;
                float maxSafeAmp = Mathf.Min(0.28f, (gap - minRequiredGap) * 0.5f);
                if (maxSafeAmp >= 0.10f)
                {
                    barDriftAmp = Range(0.10f, maxSafeAmp);
                    float maxSpeed = (_settings.maxBrickLinearSpeed * 0.72f) / barDriftAmp;
                    barDriftSpeed = Mathf.Min(Mathf.Max(0.45f, profile.brickDriftSpeed * 0.85f), maxSpeed);
                }
            }

            float gapCenter = _hasPendingGap
                ? ClampGapCenter(_pendingGapCenter, gap + 2f * barDriftAmp)
                : ChooseFirstGapCenter(gap);

            if (threeSection)
            {
                int primarySide = gapCenter >= 0f ? 1 : -1;
                gapCenter = primarySide * 1.04f;
                gapCenter = ClampGapCenter(gapCenter, gap);
            }

            float nextGap = ChooseNextGapCenter(gapCenter, gap, spacing, profile, family);
            _pendingGapCenter = nextGap;
            _hasPendingGap = true;

            GateLayout layout = new GateLayout
            {
                gateId = _nextGateId++,
                gateIndex = _gateIndex,
                patternIndex = _gateIndex,
                arrangementName = ProceduralNames[(int)archetype],
                worldY = _nextY,
                playfieldHalfWidth = _settings.playfieldHalfWidth,
                gapCenterX = gapCenter,
                gapWidth = gap,
                barHeight = Mathf.Max(leftH, rightH),
                leftBarHeight = leftH,
                rightBarHeight = rightH,
                leftBarOffsetY = leftOffY,
                rightBarOffsetY = rightOffY,
                barDriftSpeed = barDriftSpeed,
                barDriftAmplitude = barDriftAmp,
                barDriftPhase = _gateIndex * 0.9f,
                barDynamicTiming = profile.allowDynamicTiming && barDriftAmp > 0.01f,
                segmentHeight = spacing,
                nextGapCenterX = nextGap,
                themeIndex = (_gateIndex / Mathf.Max(1, _settings.gatesPerColorTheme)) % 2,
                pattern = family,
                stage = profile.stage,
                level = profile.score,
                tier = profile.tier,
                colliderInset = _settings.brickColliderInset
            };

            if (threeSection)
            {
                int primarySide = gapCenter >= 0f ? 1 : -1;
                ApplyThreeSectionCenterBar(ref layout, primarySide, Range(0.66f, 0.78f));
            }

            PlaceProceduralBricks(ref layout, profile, archetype, family);
            return layout;
        }

        private void ApplyThreeSectionCenterBar(ref GateLayout layout, int primarySide, float width)
        {
            float gapHalf = layout.gapWidth * 0.5f;
            float centerX = primarySide < 0
                ? (layout.gapCenterX + gapHalf + width * 0.5f)
                : (layout.gapCenterX - gapHalf - width * 0.5f);

            layout.hasCenterBar = true;
            layout.centerBarWidth = width;
            layout.centerBarX = centerX;
            layout.centerBarHeight = Mathf.Clamp(layout.barHeight * 0.92f, 0.44f, 0.62f);
            layout.centerBarOffsetY = 0f;
        }

        private ProceduralArchetype ChooseProceduralArchetype(in DifficultyProfile profile)
        {
            ObstacleMechanicFlags m = profile.unlockedMechanics;
            bool allowHard = (m & ObstacleMechanicFlags.MultipleNarrow) != 0;
            bool allowExpert = (m & ObstacleMechanicFlags.DisappearingAndCombined) != 0;
            bool allowMaster = (m & ObstacleMechanicFlags.DynamicMaster) != 0;

            int maxExclusive = allowMaster ? 12 : (allowExpert ? 11 : (allowHard ? 9 : 6));
            int prevProc = _lastArchetype >= 100 ? _lastArchetype - 100 : -1;

            float total = 0f;
            for (int i = 0; i < maxExclusive; i++)
            {
                if (i == prevProc) continue; // Strict Rule 2: never repeat immediately previous archetype.
                ProceduralArchetype a = (ProceduralArchetype)i;
                ObstaclePattern fam = MapArchetypeToFamily(a);
                if (_samePatternStreak >= 2 && fam == _lastPattern) continue;
                total += ArchetypeWeight(a, profile);
            }

            if (total <= 0.001f)
            {
                return (ProceduralArchetype)((prevProc + 1) % maxExclusive);
            }

            float pick = Next01() * total;
            for (int i = 0; i < maxExclusive; i++)
            {
                if (i == prevProc) continue;
                ProceduralArchetype a = (ProceduralArchetype)i;
                ObstaclePattern fam = MapArchetypeToFamily(a);
                if (_samePatternStreak >= 2 && fam == _lastPattern) continue;
                float w = ArchetypeWeight(a, profile);
                if (w <= 0f) continue;
                pick -= w;
                if (pick <= 0f) return a;
            }

            return (ProceduralArchetype)((prevProc + 1) % maxExclusive);
        }

        private static float ArchetypeWeight(ProceduralArchetype a, in DifficultyProfile p)
        {
            switch (a)
            {
                case ProceduralArchetype.VariedLengths: return p.score <= 40 ? 1.1f : 0.6f;
                case ProceduralArchetype.OffsetBars: return p.score <= 40 ? 1.1f : 0.7f;
                case ProceduralArchetype.ThreeSectionDualGap: return 0.9f;
                case ProceduralArchetype.MovingSquareSingle: return p.score <= 40 ? 1.6f : 0.9f;
                case ProceduralArchetype.AlternatingStagger: return p.score <= 40 ? 1.2f : 0.8f;
                case ProceduralArchetype.VariedSpacingMulti: return p.score <= 40 ? 1.2f : 0.8f;
                case ProceduralArchetype.MovingHorizontalBars: return 1.4f;
                case ProceduralArchetype.NarrowFlankingPassages: return 1.3f;
                case ProceduralArchetype.DualMovingSquares: return 1.3f;
                case ProceduralArchetype.MovingStaticCombo: return 1.5f;
                case ProceduralArchetype.DisappearingPassages: return 1.7f;
                case ProceduralArchetype.MasterDynamicComplex: return 1.9f;
                default: return 1f;
            }
        }

        private static ObstaclePattern MapArchetypeToFamily(ProceduralArchetype a)
        {
            switch (a)
            {
                case ProceduralArchetype.VariedLengths:
                case ProceduralArchetype.ThreeSectionDualGap:
                    return ObstaclePattern.ShortAndLong;
                case ProceduralArchetype.OffsetBars:
                case ProceduralArchetype.AlternatingStagger:
                    return ObstaclePattern.OffsetBricks;
                case ProceduralArchetype.MovingSquareSingle:
                case ProceduralArchetype.VariedSpacingMulti:
                case ProceduralArchetype.DualMovingSquares:
                case ProceduralArchetype.MovingHorizontalBars:
                    return ObstaclePattern.MovingBricks;
                case ProceduralArchetype.NarrowFlankingPassages:
                    return ObstaclePattern.NarrowPassages;
                case ProceduralArchetype.MovingStaticCombo:
                case ProceduralArchetype.DisappearingPassages:
                case ProceduralArchetype.MasterDynamicComplex:
                    return ObstaclePattern.MovingAndDisappearing;
                default:
                    return ObstaclePattern.WideGap;
            }
        }

        private void PlaceProceduralBricks(ref GateLayout layout, in DifficultyProfile profile, ProceduralArchetype archetype, ObstaclePattern family)
        {
            layout.smallBrickLower = default;
            layout.smallBrickUpper = default;

            float b = _settings.brickSize;
            float spacing = layout.segmentHeight;
            float barTop = Mathf.Max(layout.barHeight * 0.5f, layout.MaxBarTopOffset);
            float freeBottom = barTop;
            float freeTop = spacing - Mathf.Max(barTop, 0.36f);
            float equalGap = (freeTop - freeBottom - 2f * b) / 3f;
            float rowA = freeBottom + equalGap + b * 0.5f;
            float rowB = freeTop - equalGap - b * 0.5f;
            float rowMid = (freeBottom + freeTop) * 0.5f;

            // Varied vertical brick height within safe bounds.
            float minVert = 2f * _settings.playerHalfExtent + 0.34f;
            float safeHalf = b * 0.5f;
            float minSingleY = barTop + minVert + safeHalf;
            float maxSingleY = spacing - Mathf.Max(barTop, 0.36f) - minVert - safeHalf;
            if (maxSingleY > minSingleY + 0.05f)
            {
                float offset = Range(-0.5f, 0.5f) * (maxSingleY - minSingleY) * Mathf.Clamp01(profile.heightVariationAmount);
                rowMid = Mathf.Clamp(rowMid + offset, minSingleY, maxSingleY);
            }

            bool canMove = (profile.unlockedMechanics & ObstacleMechanicFlags.MovingBricks) != 0 && profile.brickDriftSpeed > 0.001f;
            bool canDualMove = canMove && profile.allowMultipleMoving;
            bool canDisappear = (profile.unlockedMechanics & ObstacleMechanicFlags.DisappearingAndCombined) != 0;
            float drift = canMove ? profile.brickDriftSpeed : 0f;
            float amp = canMove ? profile.brickDriftAmplitude : 0f;
            float phase = _gateIndex * 1.1f;

            switch (archetype)
            {
                case ProceduralArchetype.NarrowFlankingPassages:
                {
                    float flankDrift = drift * 0.6f;
                    float flankAmp = amp * 0.6f;
                    layout.smallBrickLower = BuildBrick(layout, profile, rowMid, -1, true, flankDrift, flankAmp, phase, false, false, false);
                    layout.smallBrickUpper = BuildBrick(layout, profile, rowMid, 1, true, canDualMove ? flankDrift : 0f, canDualMove ? flankAmp : 0f, phase + Mathf.PI, false, false, false);
                    break;
                }
                case ProceduralArchetype.DisappearingPassages:
                case ProceduralArchetype.MasterDynamicComplex:
                {
                    int side = PreferredSide(layout, rowA);
                    bool allowRotTwoRows = (freeTop - freeBottom) >= 3f * (2f * _settings.playerHalfExtent + 0.31f) + 4f * (b * 0.70710678f);
                    bool canFitTwoRows = (freeTop - freeBottom) >= 3f * (2f * _settings.playerHalfExtent + 0.31f) + 2f * b;
                    layout.smallBrickLower = BuildBrick(layout, profile, canFitTwoRows ? rowA : rowMid, side, false, drift, amp, phase,
                        canDisappear, canDisappear && allowRotTwoRows, false);
                    if (canFitTwoRows)
                    {
                        layout.smallBrickUpper = BuildBrick(layout, profile, rowB, -side, false, drift * 0.85f, amp * 0.85f, phase + Mathf.PI * 0.65f,
                            canDisappear && Next01() < profile.disappearingChance, canDisappear && allowRotTwoRows, false);
                    }
                    break;
                }
                case ProceduralArchetype.MovingStaticCombo:
                {
                    // Explicit moving + static brick combination (Score 61+).
                    int side = PreferredSide(layout, rowA);
                    layout.smallBrickLower = BuildBrick(layout, profile, rowA, side, false, drift, amp, phase, false, false, false);
                    layout.smallBrickUpper = BuildBrick(layout, profile, rowB, -side, false, 0f, 0f, phase, canDisappear, false, true);
                    break;
                }
                case ProceduralArchetype.DualMovingSquares:
                case ProceduralArchetype.VariedSpacingMulti:
                {
                    int side = PreferredSide(layout, rowA);
                    layout.smallBrickLower = BuildBrick(layout, profile, rowA, side, false, drift, amp, phase, false, false, false);
                    layout.smallBrickUpper = BuildBrick(layout, profile, rowB, -side, false, canDualMove ? drift * 0.85f : 0f, canDualMove ? amp * 0.85f : 0f,
                        phase + Mathf.PI * 0.65f, false, false, false);
                    break;
                }
                case ProceduralArchetype.MovingSquareSingle:
                case ProceduralArchetype.MovingHorizontalBars:
                {
                    bool dualOnMovingBars = archetype == ProceduralArchetype.MovingHorizontalBars && canDualMove;
                    float lowerY = dualOnMovingBars ? rowA : rowMid;
                    int side = PreferredSide(layout, lowerY);
                    layout.smallBrickLower = BuildBrick(layout, profile, lowerY, side, false, drift, amp, phase, false, false, true);
                    if (dualOnMovingBars)
                    {
                        layout.smallBrickUpper = BuildBrick(layout, profile, rowB, -side, false, 0f, 0f, phase, false, false, false);
                    }
                    break;
                }
                default: // VariedLengths, OffsetBars, ThreeSectionDualGap, AlternatingStagger
                {
                    int side = PreferredSide(layout, rowA);
                    layout.smallBrickLower = BuildBrick(layout, profile, rowA, side, false, drift * 0.75f, amp * 0.75f, phase, false, false, false);
                    if (archetype == ProceduralArchetype.AlternatingStagger || profile.score >= 30)
                    {
                        layout.smallBrickUpper = BuildBrick(layout, profile, rowB, -side, false, 0f, 0f, phase, false, false, false);
                    }
                    break;
                }
            }
        }

        // ================================================================== Signature & Uniqueness

        private static int ComputeSignature(in GateLayout l, int archetypeTag)
        {
            int gapBucket = l.gapCenterX < -0.25f ? 0 : (l.gapCenterX > 0.25f ? 2 : 1);
            int offsetBit = (Mathf.Abs(l.leftBarOffsetY) > 0.05f || Mathf.Abs(l.rightBarOffsetY) > 0.05f) ? 1 : 0;
            int centerBit = l.hasCenterBar ? 1 : 0;
            int barMoveBit = l.barDriftAmplitude > 0.01f ? 1 : 0;
            int brickCount = (l.smallBrickLower.active ? 1 : 0) + (l.smallBrickUpper.active ? 1 : 0);
            int brickMoveBit = (l.smallBrickLower.driftAmplitude > 0.01f || l.smallBrickUpper.driftAmplitude > 0.01f) ? 1 : 0;
            int blinkBit = (l.smallBrickLower.blinkPeriod > 0.1f || l.smallBrickUpper.blinkPeriod > 0.1f) ? 1 : 0;
            int blueBit = (l.smallBrickLower.themeIndexOverride == 2 || l.smallBrickUpper.themeIndexOverride == 2) ? 1 : 0;

            int sig = (archetypeTag & 0xFF);
            sig = (sig << 2) | gapBucket;
            sig = (sig << 1) | offsetBit;
            sig = (sig << 1) | centerBit;
            sig = (sig << 1) | barMoveBit;
            sig = (sig << 2) | brickCount;
            sig = (sig << 1) | brickMoveBit;
            sig = (sig << 1) | blinkBit;
            sig = (sig << 1) | blueBit;
            return sig;
        }

        private void MutateToBreakSignature(ref GateLayout layout, in DifficultyProfile profile)
        {
            // Flip subtle vertical bar offset or small brick blue accent to guarantee visual & structural distinctness.
            if (Mathf.Abs(layout.leftBarOffsetY) < 0.05f)
            {
                layout.leftBarOffsetY = 0.22f;
                layout.rightBarOffsetY = -0.22f;
            }
            else
            {
                layout.leftBarOffsetY = 0f;
                layout.rightBarOffsetY = 0f;
            }

            if (layout.smallBrickLower.active && (profile.unlockedMechanics & ObstacleMechanicFlags.BlueSquareBricks) != 0)
            {
                layout.smallBrickLower.themeIndexOverride = layout.smallBrickLower.themeIndexOverride == 2 ? 0 : 2;
            }
        }

        // ================================================================== Gaps & Brick Builder

        private float MaxGapCenter(float gap) =>
            Mathf.Max(0f, _settings.playfieldHalfWidth - _settings.minSideBarWidth - gap * 0.5f);

        private float ClampGapCenter(float x, float gap)
        {
            float m = MaxGapCenter(gap);
            return Mathf.Clamp(x, -m, m);
        }

        private float ChooseFirstGapCenter(float gap)
        {
            _lastSide = 0;
            return 0f;
        }

        private float ChooseNextGapCenter(float current, float gap, float spacing, in DifficultyProfile profile, ObstaclePattern pattern)
        {
            float m = MaxGapCenter(gap);
            float maxShift = _settings.maxPathSlope * spacing;
            float target;

            if (pattern == ObstaclePattern.ShortAndLong)
            {
                int side = current <= 0f ? 1 : -1;
                target = side * m * Range(0.68f, 0.96f);
                _lastSide = side;
            }
            else if (pattern == ObstaclePattern.OffsetBricks || Next01() < profile.sideGapBias)
            {
                int side = _lastSide >= 0 ? -1 : 1;
                target = side * m * Range(0.42f, 0.88f);
                _lastSide = side;
            }
            else
            {
                target = Range(-0.32f, 0.32f) * m;
                _lastSide = 0;
            }

            target = Mathf.Clamp(target, current - maxShift, current + maxShift);
            return Mathf.Clamp(target, -m, m);
        }

        private SmallBrickLayout BuildBrick(
            in GateLayout layout,
            in DifficultyProfile profile,
            float rowY,
            int side,
            bool hugCorridor,
            float drift,
            float amp,
            float phase,
            bool forceBlink,
            bool allowRotate,
            bool forceBlue)
        {
            bool wantsBlink = forceBlink && profile.disappearingChance > 0.001f;
            bool wantsRotate = allowRotate && profile.rotatingChance > 0.001f && Next01() < profile.rotatingChance;
            float rotSpeed = wantsRotate ? (Next01() < 0.5f ? -1f : 1f) * Mathf.Max(55f, profile.rotationSpeedDeg) : 0f;
            float halfExtent = rotSpeed != 0f ? _settings.brickSize * 0.70710678f : _settings.brickSize * 0.5f;

            if (!SideRegion(layout, rowY, side, halfExtent, out float regionMin, out float regionMax))
            {
                if (hugCorridor) return default;
                side = -side;
                if (!SideRegion(layout, rowY, side, halfExtent, out regionMin, out regionMax))
                {
                    if (rotSpeed == 0f) return default;
                    rotSpeed = 0f;
                    halfExtent = _settings.brickSize * 0.5f;
                    if (!SideRegion(layout, rowY, side, halfExtent, out regionMin, out regionMax)) return default;
                }
            }

            float bias;
            if (hugCorridor) bias = side < 0 ? 0.88f : 0.12f;
            else if (profile.score <= 10) bias = side < 0 ? Range(0.12f, 0.42f) : Range(0.58f, 0.88f);
            else bias = Range(0.15f, 0.85f);

            float width = regionMax - regionMin;
            float a = drift > 0.001f ? Mathf.Min(amp, width * 0.5f) : 0f;
            bool actuallyMoving = drift > 0.001f && a > 0.02f;
            float origin = Mathf.Lerp(regionMin + a, regionMax - a, Mathf.Clamp01(bias));

            bool canBlue = (profile.unlockedMechanics & ObstacleMechanicFlags.BlueSquareBricks) != 0;
            bool useBlueSquare = canBlue && (forceBlue || (profile.blueSquareChance > 0.01f && Next01() < profile.blueSquareChance));

            return new SmallBrickLayout
            {
                active = true,
                localPosition = new Vector2(origin, rowY),
                size = _settings.brickSize,
                driftSpeed = actuallyMoving ? drift : 0f,
                driftAmplitude = actuallyMoving ? a : 0f,
                driftPhase = phase,
                minLocalX = regionMin,
                maxLocalX = regionMax,
                blinkPeriod = wantsBlink ? Range(2.6f, 3.4f) : 0f,
                blinkDutyCycle = 0.58f,
                blinkPhase = wantsBlink ? Range(0f, 2.5f) : 0f,
                rotationSpeedDeg = rotSpeed,
                dynamicTiming = actuallyMoving && profile.allowDynamicTiming,
                themeIndexOverride = useBlueSquare ? 2 : 0
            };
        }

        private int PreferredSide(in GateLayout layout, float rowY)
        {
            float path = PathX(layout, rowY);
            float leftRoom = path + _settings.playfieldHalfWidth;
            float rightRoom = _settings.playfieldHalfWidth - path;
            if (Mathf.Abs(leftRoom - rightRoom) < 0.3f) return Next01() < 0.5f ? -1 : 1;
            return leftRoom > rightRoom ? -1 : 1;
        }

        private bool SideRegion(in GateLayout layout, float rowY, int side, float halfExtent, out float min, out float max)
        {
            float wc = _settings.CorridorHalfWidth;
            float p0 = PathX(layout, rowY - halfExtent);
            float p1 = PathX(layout, rowY + halfExtent);
            float pMin = Mathf.Min(p0, p1);
            float pMax = Mathf.Max(p0, p1);
            float edge = _settings.playfieldHalfWidth - halfExtent;

            if (side < 0)
            {
                min = -edge;
                max = pMin - wc - halfExtent;
            }
            else
            {
                min = pMax + wc + halfExtent;
                max = edge;
            }

            return max - min >= 0.05f;
        }

        public static float PathX(in GateLayout layout, float localY)
        {
            float t = layout.segmentHeight > 0.001f ? Mathf.Clamp01(localY / layout.segmentHeight) : 0f;
            return Mathf.Lerp(layout.gapCenterX, layout.nextGapCenterX, t);
        }

        private float Next01() => (float)_rng.NextDouble();
        private float Range(float a, float b) => a + (b - a) * Next01();
    }
}
