using UnityEngine;

namespace AmazingBricks
{
    /// <summary>
    /// Original Amazing Bricks procedural obstacle pattern generator (pure C#, zero per-gate heap allocations).
    /// <list type="bullet">
    /// <item>Generates dark muted purple opposing horizontal brick pairs + compact small square obstacles
    /// positioned above, below, and between horizontal rows.</item>
    /// <item>Score 0 immediately populates the viewport with opposing horizontal pairs at alternating positions
    /// and multiple small square obstacles at different vertical heights while leaving a safe player launch area.</item>
    /// <item>Every score (0, 1, 2, 3, ...) changes the arrangement using 6 predefined pattern families
    /// (<see cref="BrickPatternFamily"/>) with 1-step corridor lookahead so consecutive corridors stay continuous
    /// and mathematically validated.</item>
    /// </list>
    /// </summary>
    public sealed class BrickPatternGenerator
    {
        private readonly BrickPatternConfig _patternConfig;
        private readonly GameConfig _gameConfig;
        private System.Random _rng;
        private int _seed;
        private int _formationIndex;
        private int _nextFormationId = 1;
        private float _nextY;

        // 1-step lookahead state so Gate N's nextPassageCenterX matches Gate N+1's exact safePassageCenterX.
        private bool _hasPending;
        private BrickPatternFamily _pendingFamily;
        private float _pendingPassageX;
        private int _pendingSquareSide;

        private BrickPatternFamily _lastFamily = (BrickPatternFamily)(-1);
        private BrickPatternFamily _secondLastFamily = (BrickPatternFamily)(-1);
        private int _lastSignature = -1;
        private int _lastSquareHeightBucket = -1;
        private int _lastSquareCount = -1;
        private int _lastPassageSide;
        private float _lastPassageX;

        public int FormationIndex => _formationIndex;
        public float NextFormationY => _nextY;
        public int FallbackCount { get; private set; }
        public int Seed => _seed;

        public BrickPatternGenerator(BrickPatternConfig patternConfig, GameConfig gameConfig, int seed = 1)
        {
            _patternConfig = patternConfig != null ? patternConfig : ScriptableObject.CreateInstance<BrickPatternConfig>();
            _gameConfig = gameConfig;
            Reset(seed);
        }

        public void Reset(int seed)
        {
            _seed = seed != 0 ? seed : 1;
            _rng = new System.Random(_seed);
            _formationIndex = 0;
            _nextY = _gameConfig != null ? _gameConfig.firstGateY : -1.20f;
            _hasPending = false;
            _pendingFamily = BrickPatternFamily.TwoStaggeredSquares;
            _pendingPassageX = -0.35f;
            _pendingSquareSide = 1;
            _lastFamily = (BrickPatternFamily)(-1);
            _secondLastFamily = (BrickPatternFamily)(-1);
            _lastSignature = -1;
            _lastSquareHeightBucket = -1;
            _lastSquareCount = -1;
            _lastPassageSide = 0;
            _lastPassageX = 0f;
            FallbackCount = 0;
        }

        public BrickFormationData NextFormation(in DifficultyProfile profile, float playerY = float.NegativeInfinity)
        {
            float minClearance = _gameConfig != null ? _gameConfig.minSpawnClearanceAbovePlayer : 1.95f;
            if (!float.IsNegativeInfinity(playerY))
            {
                float minAllowedY = playerY + minClearance;
                if (_nextY < minAllowedY) _nextY = minAllowedY;
            }

            int score = Mathf.Max(0, profile.score);
            int level = BrickPatternConfig.GetLevelForScore(score);
            BrickLevelRule rule = _patternConfig.EvaluateRuleForScore(score);
            var valCtx = PatternValidator.ValidationContext.Create(
                _gameConfig,
                _patternConfig,
                profile.speedMultiplier > 0.1f ? profile.speedMultiplier : 1f);

            int cols = Mathf.Max(6, _patternConfig.gridColumns);
            float halfW = _patternConfig.PlayfieldHalfWidth;
            float colW = _patternConfig.ColumnWidth;
            float thickness = _patternConfig.horizontalBrickThickness;
            float minSideW = Mathf.Max(0.45f, _patternConfig.minSideBarWidth);
            float spacing = ResolveSpacing(score, rule, profile);

            // Resolve this formation's family and passage X from lookahead (or curated opening table).
            BrickPatternFamily family;
            float gapWidth;
            float passageX;
            ResolveCurrentPlan(score, rule, profile, halfW, minSideW, valCtx, out family, out gapWidth, out passageX);

            // Plan the NEXT formation's family and passage X now so this segment's corridor connects cleanly.
            PlanNextFormation(score, _formationIndex + 1, family, passageX, gapWidth, spacing, rule, profile, halfW, minSideW, valCtx,
                out BrickPatternFamily nextFamily, out float nextPassageX);

            BrickFormationData data = BuildFormation(
                family, score, level, rule, profile, cols, halfW, colW, thickness, minSideW,
                spacing, gapWidth, passageX, nextPassageX, valCtx);

            // Strict every-score uniqueness: never repeat the immediately previous signature.
            if (_formationIndex > 0 && data.signature == _lastSignature)
            {
                MutateSquaresForUniqueness(ref data, rule, profile, cols, halfW, colW, valCtx);
                data.signature = ComputeSignature(data);
            }

            if (!PatternValidator.ValidateFormation(data, valCtx, out _))
            {
                FallbackCount++;
                data = BuildSafeFallback(
                    family, score, level, cols, halfW, colW, thickness, minSideW,
                    spacing, passageX, nextPassageX, valCtx);
            }

            _secondLastFamily = _lastFamily;
            _lastFamily = data.patternFamily;
            _lastSignature = data.signature;
            _lastSquareCount = data.ActiveSquareCount;
            _lastPassageX = data.safePassageCenterX;
            _lastPassageSide = data.safePassageCenterX > 0.18f ? 1 : (data.safePassageCenterX < -0.18f ? -1 : 0);

            _hasPending = true;
            _pendingFamily = nextFamily;
            _pendingPassageX = data.nextPassageCenterX;
            _pendingSquareSide = -_pendingSquareSide;

            _nextY += data.verticalSpacing;
            _formationIndex++;
            return data;
        }

        private float ResolveSpacing(int score, in BrickLevelRule rule, in DifficultyProfile profile)
        {
            float baseSpacing = BrickPatternConfig.ComputePerScoreSpacing(score);
            // Subtle per-score rhythm variance so consecutive rows never feel copy-pasted while staying close to reference.
            float wave = (_formationIndex % 3 == 0) ? 0.04f : ((_formationIndex % 3 == 1) ? -0.04f : 0.08f);
            return Mathf.Clamp(baseSpacing + wave, 4.18f, 4.66f);
        }

        private void ResolveCurrentPlan(
            int score,
            in BrickLevelRule rule,
            in DifficultyProfile profile,
            float halfW,
            float minSideW,
            in PatternValidator.ValidationContext valCtx,
            out BrickPatternFamily family,
            out float gapWidth,
            out float passageX)
        {
            float baseGap = ComputeTargetGap(score, rule, profile, halfW, minSideW, valCtx);

            // Curated Score 0–5 opening sequence (when starting from Score 0):
            // Score 0 & Score 1 are both immediately visible on pressing PLAY, and every score 0, 1, 2, 3, 4, 5
            // visibly changes pattern family, horizontal opening side, brick lengths, and square arrangement.
            if (_formationIndex < 6 && score <= 5)
            {
                switch (_formationIndex)
                {
                    case 0: // Score 0: Short left + long right (asymmetric left-center opening straddling x=0 for safe left/right first tap) + 2 staggered squares
                        family = BrickPatternFamily.TwoStaggeredSquares;
                        gapWidth = Mathf.Clamp(baseGap + 0.08f, valCtx.minPassageWidth + 0.34f, 2.66f);
                        passageX = ClampPassageCenter(-0.18f, gapWidth, halfW, minSideW);
                        return;
                    case 1: // Score 1 (visible at top of Score 0!): Long left brick + right-side opening + staggered squares
                        family = BrickPatternFamily.LeftBrickRightOpening;
                        gapWidth = Mathf.Clamp(baseGap, valCtx.minPassageWidth + 0.28f, 2.54f);
                        passageX = ClampPassageCenter(0.66f, gapWidth, halfW, minSideW);
                        return;
                    case 2: // Score 2: Balanced opposing bricks with central gap + single prominent mid square
                        family = BrickPatternFamily.OpposingCenterGap;
                        gapWidth = Mathf.Clamp(baseGap, valCtx.minPassageWidth + 0.25f, 2.50f);
                        passageX = ClampPassageCenter(-0.04f, gapWidth, halfW, minSideW);
                        return;
                    case 3: // Score 3: Long right brick + left-side opening + 2 vertically staggered squares
                        family = BrickPatternFamily.RightBrickLeftOpening;
                        gapWidth = Mathf.Clamp(baseGap, valCtx.minPassageWidth + 0.22f, 2.46f);
                        passageX = ClampPassageCenter(-0.82f, gapWidth, halfW, minSideW);
                        return;
                    case 4: // Score 4: Single prominent upper square + right-center opposing pair
                        family = BrickPatternFamily.SingleSquareObstacle;
                        gapWidth = Mathf.Clamp(baseGap, valCtx.minPassageWidth + 0.20f, 2.43f);
                        passageX = ClampPassageCenter(0.42f, gapWidth, halfW, minSideW);
                        return;
                    default: // Score 5: Mixed asymmetric bricks + multi-square combo
                        family = BrickPatternFamily.MixedSquareAndHorizontal;
                        gapWidth = Mathf.Clamp(baseGap, valCtx.minPassageWidth + 0.18f, 2.40f);
                        passageX = ClampPassageCenter(-0.56f, gapWidth, halfW, minSideW);
                        return;
                }
            }

            if (_hasPending)
            {
                family = _pendingFamily;
                if (family == _lastFamily)
                {
                    family = ChooseNextFamily(score, _lastFamily, _secondLastFamily, _pendingPassageX);
                }
                gapWidth = AdjustGapForFamily(family, baseGap, halfW, minSideW, valCtx);
                passageX = ClampPassageCenter(_pendingPassageX, gapWidth, halfW, minSideW);
            }
            else
            {
                family = ChooseNextFamily(score, _lastFamily, _secondLastFamily, 0f);
                gapWidth = AdjustGapForFamily(family, baseGap, halfW, minSideW, valCtx);
                passageX = ChoosePassageForFamily(family, 0f, gapWidth, halfW, minSideW, 10f);
            }
        }

        private void PlanNextFormation(
            int currentScore,
            int nextIndex,
            BrickPatternFamily currentFamily,
            float currentPassageX,
            float currentGapWidth,
            float spacing,
            in BrickLevelRule rule,
            in DifficultyProfile profile,
            float halfW,
            float minSideW,
            in PatternValidator.ValidationContext valCtx,
            out BrickPatternFamily nextFamily,
            out float nextPassageX)
        {
            float maxShift = valCtx.maxPathSlope * spacing * 0.92f;

            if (nextIndex < 6 && currentScore <= 5)
            {
                float target;
                switch (nextIndex)
                {
                    case 1: nextFamily = BrickPatternFamily.LeftBrickRightOpening; target = 0.66f; break;
                    case 2: nextFamily = BrickPatternFamily.OpposingCenterGap; target = -0.04f; break;
                    case 3: nextFamily = BrickPatternFamily.RightBrickLeftOpening; target = -0.82f; break;
                    case 4: nextFamily = BrickPatternFamily.SingleSquareObstacle; target = 0.42f; break;
                    default: nextFamily = BrickPatternFamily.MixedSquareAndHorizontal; target = -0.56f; break;
                }

                float nextGapEst = Mathf.Max(valCtx.minPassageWidth + 0.18f, currentGapWidth - 0.03f);
                target = Mathf.Clamp(target, currentPassageX - maxShift, currentPassageX + maxShift);
                nextPassageX = ClampPassageCenter(target, nextGapEst, halfW, minSideW);
                return;
            }

            nextFamily = ChooseNextFamily(currentScore + 1, currentFamily, _lastFamily, currentPassageX);
            float nextBaseGap = Mathf.Clamp(
                BrickPatternConfig.ComputePerScorePassageFraction(currentScore + 1) * _patternConfig.playfieldWidth,
                valCtx.minPassageWidth,
                halfW * 2f - minSideW * 2f);
            float estimatedNextGap = AdjustGapForFamily(nextFamily, nextBaseGap, halfW, minSideW, valCtx);
            nextPassageX = ChoosePassageForFamily(nextFamily, currentPassageX, estimatedNextGap, halfW, minSideW, maxShift);
        }

        private BrickPatternFamily ChooseNextFamily(
            int score,
            BrickPatternFamily previous,
            BrickPatternFamily twoBack,
            float currentPassageX)
        {
            // Every single score changes pattern family cleanly across all 6 predefined families,
            // strictly forbidding 1-back repetition and strongly penalizing 2-back repetition so
            // score 0, 1, 2, 3, 4, 5, 6, ... always feel visibly fresh.
            float[] weights = new float[6];
            bool easy = score <= 5;
            bool easyMed = score >= 6 && score <= 15;
            bool medium = score >= 16 && score <= 30;

            weights[(int)BrickPatternFamily.LeftBrickRightOpening]    = easy ? 1.20f : (easyMed ? 1.35f : 1.20f);
            weights[(int)BrickPatternFamily.RightBrickLeftOpening]    = easy ? 1.20f : (easyMed ? 1.35f : 1.20f);
            weights[(int)BrickPatternFamily.OpposingCenterGap]        = easy ? 1.20f : (easyMed ? 1.15f : (medium ? 1.05f : 0.95f));
            weights[(int)BrickPatternFamily.SingleSquareObstacle]     = easy ? 1.15f : (easyMed ? 1.15f : 1.00f);
            weights[(int)BrickPatternFamily.TwoStaggeredSquares]      = easy ? 1.35f : (easyMed ? 1.40f : 1.45f);
            weights[(int)BrickPatternFamily.MixedSquareAndHorizontal] = easy ? 1.00f : (easyMed ? 1.30f : (medium ? 1.50f : 1.70f));

            // Encourage crisp left <-> right alternation after strongly biased passages.
            if (currentPassageX < -0.28f) weights[(int)BrickPatternFamily.LeftBrickRightOpening] *= 1.50f;
            if (currentPassageX > 0.28f)  weights[(int)BrickPatternFamily.RightBrickLeftOpening] *= 1.50f;
            if (Mathf.Abs(currentPassageX) < 0.20f) weights[(int)BrickPatternFamily.OpposingCenterGap] *= 0.25f;

            // Never repeat immediately previous family; strongly de-weight 2-back family.
            if ((int)previous >= 0 && (int)previous < weights.Length) weights[(int)previous] = 0f;
            if ((int)twoBack >= 0 && (int)twoBack < weights.Length) weights[(int)twoBack] *= 0.20f;

            float total = 0f;
            for (int i = 0; i < weights.Length; i++) total += weights[i];
            if (total <= 0.001f)
            {
                return (BrickPatternFamily)(((int)previous + 1) % 6);
            }

            float pick = Next01() * total;
            for (int i = 0; i < weights.Length; i++)
            {
                if (weights[i] <= 0f) continue;
                pick -= weights[i];
                if (pick <= 0f) return (BrickPatternFamily)i;
            }

            return (BrickPatternFamily)(((int)previous + 1) % 6);
        }

        private float ComputeTargetGap(
            int score,
            in BrickLevelRule rule,
            in DifficultyProfile profile,
            float halfW,
            float minSideW,
            in PatternValidator.ValidationContext valCtx)
        {
            float perScoreGap = BrickPatternConfig.ComputePerScorePassageFraction(score) * _patternConfig.playfieldWidth;
            float jitter = Range(-0.04f, 0.04f);
            float maxFeasible = halfW * 2f - minSideW * 2f;
            return Mathf.Clamp(perScoreGap + jitter, valCtx.minPassageWidth, Mathf.Max(valCtx.minPassageWidth, maxFeasible));
        }

        private float AdjustGapForFamily(
            BrickPatternFamily family,
            float baseGap,
            float halfW,
            float minSideW,
            in PatternValidator.ValidationContext valCtx)
        {
            float maxFeasible = Mathf.Max(valCtx.minPassageWidth, halfW * 2f - minSideW * 2f);
            switch (family)
            {
                case BrickPatternFamily.OpposingCenterGap:
                    return Mathf.Clamp(baseGap - 0.06f, valCtx.minPassageWidth, maxFeasible);
                case BrickPatternFamily.SingleSquareObstacle:
                    return Mathf.Clamp(baseGap + 0.08f, valCtx.minPassageWidth, maxFeasible);
                case BrickPatternFamily.MixedSquareAndHorizontal:
                    return Mathf.Clamp(baseGap + 0.04f, valCtx.minPassageWidth, maxFeasible);
                default:
                    return Mathf.Clamp(baseGap, valCtx.minPassageWidth, maxFeasible);
            }
        }

        private float ChoosePassageForFamily(
            BrickPatternFamily family,
            float currentPassageX,
            float gapWidth,
            float halfW,
            float minSideW,
            float maxShift)
        {
            float maxCenter = Mathf.Max(0.05f, halfW - minSideW - gapWidth * 0.5f);
            float target;

            switch (family)
            {
                case BrickPatternFamily.LeftBrickRightOpening:
                    // Long left horizontal brick -> opening clearly on the RIGHT side.
                    target = maxCenter * Range(0.58f, 0.96f);
                    break;

                case BrickPatternFamily.RightBrickLeftOpening:
                    // Long right horizontal brick -> opening clearly on the LEFT side.
                    target = -maxCenter * Range(0.58f, 0.96f);
                    break;

                case BrickPatternFamily.OpposingCenterGap:
                    // Balanced opposing bricks -> clean central passage with subtle micro-variation.
                    target = Range(-0.22f, 0.22f) * maxCenter;
                    break;

                case BrickPatternFamily.SingleSquareObstacle:
                case BrickPatternFamily.TwoStaggeredSquares:
                case BrickPatternFamily.MixedSquareAndHorizontal:
                default:
                {
                    // Alternate away from the previous horizontal side so successive rows zig-zag cleanly.
                    int dir = currentPassageX > 0.12f ? -1 : (currentPassageX < -0.12f ? 1 : (_lastPassageSide >= 0 ? -1 : 1));
                    float frac = family == BrickPatternFamily.MixedSquareAndHorizontal
                        ? Range(0.45f, 0.92f)
                        : Range(0.28f, 0.80f);
                    target = dir * maxCenter * frac;
                    break;
                }
            }

            // Enforce a visible horizontal passage shift on EVERY score (>= 0.42u) so consecutive rows
            // always visibly change brick lengths & opening position.
            if (Mathf.Abs(target - currentPassageX) < 0.42f)
            {
                float dir = currentPassageX >= 0f ? -1f : 1f;
                target = Mathf.Clamp(currentPassageX + dir * Mathf.Min(0.68f, maxShift), -maxCenter, maxCenter);
            }

            target = Mathf.Clamp(target, currentPassageX - maxShift, currentPassageX + maxShift);
            return Mathf.Clamp(target, -maxCenter, maxCenter);
        }

        private BrickFormationData BuildFormation(
            BrickPatternFamily family,
            int score,
            int level,
            in BrickLevelRule rule,
            in DifficultyProfile profile,
            int cols,
            float halfW,
            float colW,
            float thickness,
            float minSideW,
            float spacing,
            float gapWidth,
            float passageX,
            float nextPassageX,
            in PatternValidator.ValidationContext valCtx)
        {
            BrickFormationStyle style = MapFamilyToStyle(family, passageX);
            float gl = passageX - gapWidth * 0.5f;
            float gr = passageX + gapWidth * 0.5f;
            float leftW = Mathf.Max(minSideW, gl + halfW);
            float rightW = Mathf.Max(minSideW, halfW - gr);

            // Reconcile passage center & width strictly from clamped left/right inner edges.
            float leftInner = -halfW + leftW;
            float rightInner = halfW - rightW;
            float actualGap = Mathf.Max(valCtx.minPassageWidth, rightInner - leftInner);
            float actualCenter = (leftInner + rightInner) * 0.5f;

            // Optional subtle vertical offset on opposing horizontal bars in Mixed family at Medium+ (Score 16+),
            // strictly bounded (<= 0.08u) so the combined bar band always clears cleanly in a single jump arc.
            float leftOffY = 0f;
            float rightOffY = 0f;
            if (family == BrickPatternFamily.MixedSquareAndHorizontal && score >= DifficultyConfig.ScoreNormalStart && Next01() < 0.45f)
            {
                float sign = (_formationIndex % 2 == 0) ? 1f : -1f;
                float off = Range(0.05f, 0.08f);
                leftOffY = sign * off;
                rightOffY = -sign * off;
            }

            BrickFormationData f = new BrickFormationData
            {
                formationId = _nextFormationId++,
                formationIndex = _formationIndex,
                score = score,
                level = level,
                patternFamily = family,
                style = style,
                useFlatColor = _patternConfig.useFlatMinimalistVisuals,
                worldY = _nextY,
                playfieldHalfWidth = halfW,
                verticalSpacing = spacing,
                horizontalThickness = thickness,
                safePassageCenterX = actualCenter,
                safePassageWidth = actualGap,
                nextPassageCenterX = nextPassageX,
                themeIndex = 0, // Dark muted purple consistency
                colliderInset = _patternConfig.colliderInset
            };

            f.leftRect = MakeHorizontalSlot(
                localCenter: new Vector2(-halfW + leftW * 0.5f, leftOffY),
                width: leftW,
                thickness: thickness,
                startCol: 0,
                colSpan: Mathf.Max(1, Mathf.RoundToInt(leftW / colW)),
                anchorLeft: true,
                anchorRight: false);

            f.rightRect = MakeHorizontalSlot(
                localCenter: new Vector2(halfW - rightW * 0.5f, rightOffY),
                width: rightW,
                thickness: thickness,
                startCol: cols - Mathf.Max(1, Mathf.RoundToInt(rightW / colW)),
                colSpan: Mathf.Max(1, Mathf.RoundToInt(rightW / colW)),
                anchorLeft: false,
                anchorRight: true);

            // Optional smooth horizontal bar drift unlocked at Score 31+ (Hard / Gradual Escalation)
            // strictly bounded so effective passage width never falls below safe physical floor.
            if (rule.allowMovingRectangles && score >= DifficultyConfig.ScoreIntermediateStart &&
                family == BrickPatternFamily.MixedSquareAndHorizontal && Next01() < 0.40f)
            {
                float maxSafeAmp = Mathf.Min(0.20f, (f.safePassageWidth - (valCtx.minPassageWidth + 0.14f)) * 0.5f);
                if (maxSafeAmp >= 0.08f)
                {
                    float amp = Range(0.08f, maxSafeAmp);
                    float maxSpeed = (valCtx.maxObstacleLinearSpeed * 0.65f) / amp;
                    float speed = Mathf.Min(Mathf.Max(0.42f, profile.brickDriftSpeed * 0.72f), maxSpeed);
                    float phase = _formationIndex * 0.95f;
                    ApplyBarDrift(ref f.leftRect, speed, amp, phase, profile.allowDynamicTiming);
                    ApplyBarDrift(ref f.rightRect, speed, amp, phase, profile.allowDynamicTiming);
                }
            }

            // Place small dark muted purple square obstacles above, below, and between horizontal rows.
            PlaceSmallSquares(ref f, family, rule, profile, cols, halfW, colW, valCtx);

            f.signature = ComputeSignature(f);
            return f;
        }

        private void PlaceSmallSquares(
            ref BrickFormationData f,
            BrickPatternFamily family,
            in BrickLevelRule rule,
            in DifficultyProfile profile,
            int cols,
            float halfW,
            float colW,
            in PatternValidator.ValidationContext valCtx)
        {
            if (!rule.allowSmallSquares) return;

            float sqSize = _patternConfig.smallSquareSize;
            float sqHalf = sqSize * 0.5f;
            float barHalf = f.horizontalThickness * 0.5f + Mathf.Max(Mathf.Abs(f.leftRect.localCenter.y), Mathf.Abs(f.rightRect.localCenter.y));
            float minClear = valCtx.minVerticalClearance + sqHalf + 0.02f;

            // Match reference video cadence: lower square sits ~0.26*spacing above lower bar,
            // upper square sits ~0.74*spacing above lower bar (= ~0.26*spacing below upper bar).
            float lowY = Mathf.Max(barHalf + minClear, f.verticalSpacing * 0.265f);
            float highY = Mathf.Min(f.verticalSpacing - barHalf - minClear, f.verticalSpacing * 0.735f);
            if (highY < lowY) return;
            float midY = (lowY + highY) * 0.5f;

            bool canMove = rule.allowMovingSquares && f.score >= DifficultyConfig.ScoreNormalStart && profile.brickDriftSpeed > 0.001f;
            float driftSpeed = canMove ? profile.brickDriftSpeed : 0f;
            float driftAmp = canMove ? profile.brickDriftAmplitude : 0f;

            // Exact reference-calibrated square placements for Score 0 and Score 1 so the opening screen
            // immediately presents 2 horizontal pairs and 3 staggered small squares at distinct heights.
            if (f.formationIndex == 0 && f.score <= 5)
            {
                f.squareLower = BuildCuratedInteriorSquare(f, lowY, +1, sqSize, cols, halfW, colW, valCtx, 0.24f);
                f.squareUpper = BuildCuratedInteriorSquare(f, highY, -1, sqSize, cols, halfW, colW, valCtx, 0.24f);
                return;
            }
            if (f.formationIndex == 1 && f.score <= 5)
            {
                f.squareLower = BuildCuratedInteriorSquare(f, lowY, -1, sqSize, cols, halfW, colW, valCtx, 0.28f);
                f.squareUpper = BuildCuratedInteriorSquare(f, highY, +1, sqSize, cols, halfW, colW, valCtx, 0.28f);
                return;
            }

            bool wantsTwoSquares = false;
            switch (family)
            {
                case BrickPatternFamily.TwoStaggeredSquares:
                case BrickPatternFamily.MixedSquareAndHorizontal:
                    wantsTwoSquares = rule.allowDualSquares && (highY - lowY >= valCtx.minVerticalClearance + sqSize + 0.04f);
                    break;
                case BrickPatternFamily.SingleSquareObstacle:
                    wantsTwoSquares = false;
                    break;
                case BrickPatternFamily.LeftBrickRightOpening:
                case BrickPatternFamily.RightBrickLeftOpening:
                case BrickPatternFamily.OpposingCenterGap:
                    // Alternate 1-square vs 2-staggered-square layouts across consecutive scores for crisp per-score variety.
                    wantsTwoSquares = rule.allowDualSquares &&
                                      (highY - lowY >= valCtx.minVerticalClearance + sqSize + 0.04f) &&
                                      (_lastSquareCount != 2 || Next01() < 0.55f);
                    break;
            }

            if (wantsTwoSquares)
            {
                int firstSide = PickInteriorSide(f, lowY, halfW, _pendingSquareSide);
                float lowerJitter = Range(-0.08f, 0.14f);
                float upperJitter = Range(-0.14f, 0.08f);
                float yLow = Mathf.Clamp(lowY + lowerJitter, barHalf + minClear, midY - sqHalf - 0.18f);
                float yHigh = Mathf.Clamp(highY + upperJitter, midY + sqHalf + 0.18f, f.verticalSpacing - barHalf - minClear);
                if (yHigh - yLow < valCtx.minVerticalClearance + sqSize + 0.04f)
                {
                    yLow = lowY;
                    yHigh = highY;
                }

                bool moveLower = canMove && (family == BrickPatternFamily.MixedSquareAndHorizontal || Next01() < 0.65f);
                bool moveUpper = canMove && profile.allowMultipleMoving && Next01() < 0.55f;

                f.squareLower = BuildInteriorSquare(f, yLow, firstSide, sqSize, cols, halfW, colW, valCtx,
                    moveLower ? driftSpeed : 0f, moveLower ? driftAmp : 0f, f.formationIndex * 1.15f, profile.allowDynamicTiming);
                f.squareUpper = BuildInteriorSquare(f, yHigh, -firstSide, sqSize, cols, halfW, colW, valCtx,
                    moveUpper ? driftSpeed * 0.85f : 0f, moveUpper ? driftAmp * 0.85f : 0f,
                    f.formationIndex * 1.15f + Mathf.PI * 0.65f, profile.allowDynamicTiming);
            }
            else
            {
                // Pick a distinct vertical height bucket (0 = low, 1 = mid, 2 = high) so consecutive single-square rows vary clearly.
                int heightBucket = (_lastSquareHeightBucket + 1 + _rng.Next(0, 2)) % 3;
                _lastSquareHeightBucket = heightBucket;
                float y = heightBucket == 0 ? Mathf.Lerp(lowY, midY, 0.25f)
                        : (heightBucket == 1 ? midY : Mathf.Lerp(midY, highY, 0.75f));

                int side = PickInteriorSide(f, y, halfW, _pendingSquareSide);
                bool moveSingle = canMove && Next01() < 0.70f;
                f.squareLower = BuildInteriorSquare(f, y, side, sqSize, cols, halfW, colW, valCtx,
                    moveSingle ? driftSpeed : 0f, moveSingle ? driftAmp : 0f, f.formationIndex * 1.25f, profile.allowDynamicTiming);
            }
        }

        /// <summary>
        /// Places a small square cleanly in the active interior (near the corridor edge, matching the reference
        /// video's central visual composition rather than shoving squares out against the screen borders).
        /// </summary>
        private BrickPlacementSlot BuildCuratedInteriorSquare(
            in BrickFormationData f,
            float rowY,
            int side,
            float sqSize,
            int cols,
            float halfW,
            float colW,
            in PatternValidator.ValidationContext valCtx,
            float interiorOffset)
        {
            float half = sqSize * 0.5f;
            if (!TryComputeSafeRegionX(f, rowY, side, half, halfW, valCtx.CorridorHalfWidth, out float rMin, out float rMax))
            {
                side = -side;
                if (!TryComputeSafeRegionX(f, rowY, side, half, halfW, valCtx.CorridorHalfWidth, out rMin, out rMax))
                {
                    return default;
                }
            }

            // Hug the interior side near the corridor (closest to center of screen while strictly safe).
            float targetX = side < 0
                ? Mathf.Clamp(rMax - interiorOffset, rMin, rMax)
                : Mathf.Clamp(rMin + interiorOffset, rMin, rMax);

            int col = Mathf.Clamp(Mathf.RoundToInt((targetX + halfW) / colW - 0.5f), 0, cols - 1);
            return new BrickPlacementSlot
            {
                active = true,
                type = BrickObstacleType.SmallSquare,
                localCenter = new Vector2(targetX, rowY),
                size = new Vector2(sqSize, sqSize),
                startColumn = col,
                columnSpan = 1,
                themeIndex = 0,
                minLocalX = rMin,
                maxLocalX = rMax
            };
        }

        private BrickPlacementSlot BuildInteriorSquare(
            in BrickFormationData f,
            float rowY,
            int side,
            float sqSize,
            int cols,
            float halfW,
            float colW,
            in PatternValidator.ValidationContext valCtx,
            float driftSpeed,
            float driftAmp,
            float phase,
            bool dynamicTiming)
        {
            float half = sqSize * 0.5f;
            if (!TryComputeSafeRegionX(f, rowY, side, half, halfW, valCtx.CorridorHalfWidth, out float rMin, out float rMax))
            {
                side = -side;
                if (!TryComputeSafeRegionX(f, rowY, side, half, halfW, valCtx.CorridorHalfWidth, out rMin, out rMax))
                {
                    return default;
                }
            }

            float room = rMax - rMin;
            float amp = driftSpeed > 0.001f ? Mathf.Min(driftAmp, room * 0.42f) : 0f;
            bool moving = driftSpeed > 0.001f && amp > 0.04f;
            if (moving && driftSpeed * amp > valCtx.maxObstacleLinearSpeed)
            {
                driftSpeed = valCtx.maxObstacleLinearSpeed / amp;
            }

            float safeMin = rMin + amp;
            float safeMax = rMax - amp;
            // Bias toward the active interior near the corridor (just like the original Amazing Brick reference),
            // with controlled horizontal variation across scores.
            float interiorT = side < 0 ? Range(0.55f, 0.94f) : Range(0.06f, 0.45f);
            float centerX = Mathf.Lerp(safeMin, safeMax, interiorT);
            int col = Mathf.Clamp(Mathf.RoundToInt((centerX + halfW) / colW - 0.5f), 0, cols - 1);

            return new BrickPlacementSlot
            {
                active = true,
                type = BrickObstacleType.SmallSquare,
                localCenter = new Vector2(centerX, rowY),
                size = new Vector2(sqSize, sqSize),
                startColumn = col,
                columnSpan = 1,
                themeIndex = 0,
                driftSpeed = moving ? driftSpeed : 0f,
                driftAmplitude = moving ? amp : 0f,
                driftPhase = phase,
                minLocalX = rMin,
                maxLocalX = rMax,
                blinkPeriod = 0f,
                blinkDutyCycle = 0.58f,
                blinkPhase = 0f,
                rotationSpeedDeg = 0f,
                dynamicTiming = moving && dynamicTiming
            };
        }

        private void MutateSquaresForUniqueness(
            ref BrickFormationData f,
            in BrickLevelRule rule,
            in DifficultyProfile profile,
            int cols,
            float halfW,
            float colW,
            in PatternValidator.ValidationContext valCtx)
        {
            float sqSize = _patternConfig.smallSquareSize;
            float sqHalf = sqSize * 0.5f;
            float barHalf = f.horizontalThickness * 0.5f + Mathf.Max(Mathf.Abs(f.leftRect.localCenter.y), Mathf.Abs(f.rightRect.localCenter.y));
            float minClear = valCtx.minVerticalClearance + sqHalf + 0.02f;
            float lowY = Mathf.Max(barHalf + minClear, f.verticalSpacing * 0.265f);
            float highY = Mathf.Min(f.verticalSpacing - barHalf - minClear, f.verticalSpacing * 0.735f);
            if (highY <= lowY) return;

            if (f.squareLower.active && !f.squareUpper.active)
            {
                int oppSide = f.squareLower.localCenter.x >= 0f ? -1 : 1;
                f.squareUpper = BuildInteriorSquare(f, highY, oppSide, sqSize, cols, halfW, colW, valCtx, 0f, 0f, 0f, false);
            }
            else if (f.squareLower.active && f.squareUpper.active)
            {
                int flipped = f.squareLower.localCenter.x >= 0f ? -1 : 1;
                f.squareLower = BuildInteriorSquare(f, lowY, flipped, sqSize, cols, halfW, colW, valCtx, 0f, 0f, 0f, false);
                f.squareUpper = BuildInteriorSquare(f, highY, -flipped, sqSize, cols, halfW, colW, valCtx, 0f, 0f, 0f, false);
            }
        }

        private BrickFormationData BuildSafeFallback(
            BrickPatternFamily family,
            int score,
            int level,
            int cols,
            float halfW,
            float colW,
            float thickness,
            float minSideW,
            float spacing,
            float passageX,
            float nextPassageX,
            in PatternValidator.ValidationContext valCtx)
        {
            float gap = Mathf.Max(valCtx.minPassageWidth + 0.20f, 2.40f);
            float clampedX = ClampPassageCenter(passageX, gap, halfW, minSideW);
            float maxShift = valCtx.maxPathSlope * spacing * 0.85f;
            float clampedNext = ClampPassageCenter(Mathf.Clamp(nextPassageX, clampedX - maxShift, clampedX + maxShift), gap, halfW, minSideW);

            float leftW = Mathf.Max(minSideW, (clampedX - gap * 0.5f) + halfW);
            float rightW = Mathf.Max(minSideW, halfW - (clampedX + gap * 0.5f));

            BrickFormationData f = new BrickFormationData
            {
                formationId = _nextFormationId++,
                formationIndex = _formationIndex,
                score = score,
                level = level,
                patternFamily = family,
                style = MapFamilyToStyle(family, clampedX),
                useFlatColor = _patternConfig.useFlatMinimalistVisuals,
                worldY = _nextY,
                playfieldHalfWidth = halfW,
                verticalSpacing = spacing,
                horizontalThickness = thickness,
                safePassageCenterX = clampedX,
                safePassageWidth = gap,
                nextPassageCenterX = clampedNext,
                themeIndex = 0,
                colliderInset = _patternConfig.colliderInset,
                leftRect = MakeHorizontalSlot(new Vector2(-halfW + leftW * 0.5f, 0f), leftW, thickness, 0, Mathf.Max(1, Mathf.RoundToInt(leftW / colW)), true, false),
                rightRect = MakeHorizontalSlot(new Vector2(halfW - rightW * 0.5f, 0f), rightW, thickness, cols - Mathf.Max(1, Mathf.RoundToInt(rightW / colW)), Mathf.Max(1, Mathf.RoundToInt(rightW / colW)), false, true)
            };

            f.signature = ComputeSignature(f);
            return f;
        }

        private static BrickFormationStyle MapFamilyToStyle(BrickPatternFamily family, float passageX)
        {
            switch (family)
            {
                case BrickPatternFamily.LeftBrickRightOpening: return BrickFormationStyle.LeftHorizontal;
                case BrickPatternFamily.RightBrickLeftOpening: return BrickFormationStyle.RightHorizontal;
                case BrickPatternFamily.OpposingCenterGap: return BrickFormationStyle.CenterHorizontal;
                default: return BrickFormationStyle.SplitAsymmetric;
            }
        }

        private static float ClampPassageCenter(float x, float gapWidth, float halfW, float minSideW)
        {
            float maxCenter = Mathf.Max(0.05f, halfW - minSideW - gapWidth * 0.5f);
            return Mathf.Clamp(x, -maxCenter, maxCenter);
        }

        private static BrickPlacementSlot MakeHorizontalSlot(
            Vector2 localCenter, float width, float thickness, int startCol, int colSpan, bool anchorLeft, bool anchorRight)
        {
            return new BrickPlacementSlot
            {
                active = true,
                type = BrickObstacleType.HorizontalRectangle,
                localCenter = localCenter,
                size = new Vector2(width, thickness),
                startColumn = startCol,
                columnSpan = colSpan,
                anchorToLeftEdge = anchorLeft,
                anchorToRightEdge = anchorRight,
                themeIndex = 0,
                minLocalX = localCenter.x,
                maxLocalX = localCenter.x
            };
        }

        private static void ApplyBarDrift(ref BrickPlacementSlot slot, float speed, float amp, float phase, bool dynamicTiming)
        {
            if (!slot.active) return;
            slot.driftSpeed = speed;
            slot.driftAmplitude = amp;
            slot.driftPhase = phase;
            slot.minLocalX = slot.localCenter.x - amp;
            slot.maxLocalX = slot.localCenter.x + amp;
            slot.dynamicTiming = dynamicTiming;
        }

        private static int PickInteriorSide(in BrickFormationData f, float rowY, float halfW, int preferredSide)
        {
            float cx = PatternValidator.CorridorX(f, rowY);
            float leftRoom = cx + halfW;
            float rightRoom = halfW - cx;
            if (Mathf.Abs(leftRoom - rightRoom) > 0.55f)
            {
                return leftRoom >= rightRoom ? -1 : 1;
            }
            return preferredSide >= 0 ? 1 : -1;
        }

        private static bool TryComputeSafeRegionX(
            in BrickFormationData f, float rowY, int side, float halfSq, float halfW, float corridorHalf, out float min, out float max)
        {
            float p0 = PatternValidator.CorridorX(f, rowY - halfSq);
            float p1 = PatternValidator.CorridorX(f, rowY + halfSq);
            float pMin = Mathf.Min(p0, p1);
            float pMax = Mathf.Max(p0, p1);
            float edge = halfW - halfSq - 0.06f;

            if (side < 0)
            {
                min = -edge;
                max = pMin - corridorHalf - halfSq;
            }
            else
            {
                min = pMax + corridorHalf + halfSq;
                max = edge;
            }

            return max - min >= 0.06f;
        }

        private static int ComputeSignature(in BrickFormationData f)
        {
            int gapBucket = f.safePassageCenterX < -0.24f ? 0 : (f.safePassageCenterX > 0.24f ? 2 : 1);
            int widthRatio = Mathf.Clamp(Mathf.RoundToInt((f.leftRect.size.x - f.rightRect.size.x) * 2f) + 4, 0, 7);
            int sqSide = f.squareLower.active ? (f.squareLower.localCenter.x >= 0f ? 2 : 1) : 0;
            int sqHeight = f.squareLower.active ? Mathf.Clamp(Mathf.RoundToInt((f.squareLower.localCenter.y / Mathf.Max(1f, f.verticalSpacing)) * 3f), 0, 3) : 0;
            int moveBit = (f.squareLower.driftAmplitude > 0.01f || f.squareUpper.driftAmplitude > 0.01f || f.leftRect.driftAmplitude > 0.01f) ? 1 : 0;
            int offsetBit = Mathf.Abs(f.leftRect.localCenter.y - f.rightRect.localCenter.y) > 0.05f ? 1 : 0;

            int sig = (int)f.patternFamily;
            sig = (sig << 2) | gapBucket;
            sig = (sig << 3) | widthRatio;
            sig = (sig << 2) | f.ActiveSquareCount;
            sig = (sig << 2) | sqSide;
            sig = (sig << 2) | sqHeight;
            sig = (sig << 1) | moveBit;
            sig = (sig << 1) | offsetBit;
            return sig;
        }

        /// <summary>
        /// Converts a <see cref="BrickFormationData"/> into a runtime <see cref="GateLayout"/> so
        /// <see cref="ObstacleGate"/>, <see cref="PlayerPhysics"/>, and <see cref="AutoPilot"/> consume
        /// the exact same validated single-source geometry.
        /// </summary>
        public static GateLayout ToGateLayout(in BrickFormationData f, BrickPatternConfig patternConfig)
        {
            Color purple = patternConfig != null ? patternConfig.GetObstacleColor() : BrickPatternConfig.DefaultObstaclePurple;
            bool flat = patternConfig == null || patternConfig.useFlatMinimalistVisuals || f.useFlatColor;

            GateLayout g = new GateLayout
            {
                gateId = f.formationId,
                gateIndex = f.formationIndex,
                patternIndex = f.formationIndex,
                arrangementSignature = f.signature,
                arrangementName = $"Score {f.score} · {f.patternFamily}",
                worldY = f.worldY,
                playfieldHalfWidth = f.playfieldHalfWidth,
                gapCenterX = f.safePassageCenterX,
                gapWidth = f.safePassageWidth,
                barHeight = f.horizontalThickness,
                leftBarHeight = f.horizontalThickness,
                rightBarHeight = f.horizontalThickness,
                leftBarOffsetY = f.leftRect.active ? f.leftRect.localCenter.y : 0f,
                rightBarOffsetY = f.rightRect.active ? f.rightRect.localCenter.y : 0f,
                hideLeftBar = !f.leftRect.active,
                hideRightBar = !f.rightRect.active,
                hasCenterBar = f.centerRect.active,
                centerBarX = f.centerRect.localCenter.x,
                centerBarWidth = f.centerRect.size.x,
                centerBarHeight = f.centerRect.size.y,
                barDriftSpeed = f.leftRect.active ? f.leftRect.driftSpeed : (f.rightRect.active ? f.rightRect.driftSpeed : 0f),
                barDriftAmplitude = f.leftRect.active ? f.leftRect.driftAmplitude : (f.rightRect.active ? f.rightRect.driftAmplitude : 0f),
                barDriftPhase = f.leftRect.active ? f.leftRect.driftPhase : f.rightRect.driftPhase,
                barDynamicTiming = f.leftRect.dynamicTiming || f.rightRect.dynamicTiming,
                segmentHeight = f.verticalSpacing,
                nextGapCenterX = f.nextPassageCenterX,
                color = purple,
                smallBlueColor = purple,
                themeIndex = 0,
                useFlatColor = flat,
                patternFamily = f.patternFamily,
                colliderInset = f.colliderInset,
                level = f.score,
                smallBrickLower = ConvertSquare(f.squareLower),
                smallBrickUpper = ConvertSquare(f.squareUpper)
            };

            return g;
        }

        private static SmallBrickLayout ConvertSquare(in BrickPlacementSlot sq)
        {
            if (!sq.active) return default;
            return new SmallBrickLayout
            {
                active = true,
                localPosition = sq.localCenter,
                size = sq.size.x,
                driftSpeed = sq.driftSpeed,
                driftAmplitude = sq.driftAmplitude,
                driftPhase = sq.driftPhase,
                minLocalX = sq.minLocalX,
                maxLocalX = sq.maxLocalX,
                blinkPeriod = sq.blinkPeriod,
                blinkDutyCycle = sq.blinkDutyCycle,
                blinkPhase = sq.blinkPhase,
                rotationSpeedDeg = sq.rotationSpeedDeg,
                dynamicTiming = sq.dynamicTiming,
                themeIndexOverride = 0
            };
        }

        private float Next01() => (float)_rng.NextDouble();
        private float Range(float a, float b) => a + (b - a) * Next01();
    }
}
