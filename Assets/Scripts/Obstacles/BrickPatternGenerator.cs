using UnityEngine;

namespace AmazingBricks
{
    /// <summary>
    /// Reference-accurate virtual-grid brick placement generator for Amazing Bricks.
    /// Places clean thin horizontal rectangular bricks (Left, Right, Center, Asymmetric Split, Three-Section)
    /// with varied widths and staggered horizontal columns, paired with compact small square obstacles
    /// positioned cleanly between consecutive horizontal formations.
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
        private float _pendingPassageX;
        private bool _hasPendingPassage;
        private BrickFormationStyle _lastStyle = (BrickFormationStyle)(-1);
        private int _lastPrimaryColumn = -1;
        private int _lastSignature = -1;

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
            _nextY = _gameConfig != null ? _gameConfig.firstGateY : 2.05f;
            _pendingPassageX = 0f;
            _hasPendingPassage = false;
            _lastStyle = (BrickFormationStyle)(-1);
            _lastPrimaryColumn = -1;
            _lastSignature = -1;
            FallbackCount = 0;
        }

        public BrickFormationData NextFormation(in DifficultyProfile profile, float playerY = float.NegativeInfinity)
        {
            float minClearance = _gameConfig != null ? _gameConfig.minSpawnClearanceAbovePlayer : 2.25f;
            if (!float.IsNegativeInfinity(playerY))
            {
                float minAllowedY = playerY + minClearance;
                if (_nextY < minAllowedY) _nextY = minAllowedY;
            }

            int score = Mathf.Max(0, profile.score);
            int level = BrickPatternConfig.GetLevelForScore(score);
            BrickLevelRule rule = _patternConfig.EvaluateRuleForScore(score);
            var valCtx = PatternValidator.ValidationContext.Create(_gameConfig, _patternConfig,
                profile.speedMultiplier > 0.1f ? profile.speedMultiplier : 1f);

            int cols = Mathf.Max(6, _patternConfig.gridColumns);
            float halfW = _patternConfig.PlayfieldHalfWidth;
            float colW = _patternConfig.ColumnWidth;
            float thickness = _patternConfig.horizontalBrickThickness;
            float spacing = Mathf.Max(4.35f, Mathf.Lerp(rule.verticalSpacing, profile.gateSpacing, 0.5f));
            int themeIndex = (_formationIndex / Mathf.Max(1, _patternConfig.formationsPerTheme)) % 3; // Purple -> Mint -> Blue

            BrickFormationStyle style = ChooseStaggeredStyle(level, rule, score);
            BrickFormationData data = BuildFormation(style, score, level, rule, profile, cols, halfW, colW, thickness, spacing, themeIndex, valCtx);

            if (!PatternValidator.ValidateFormation(data, valCtx, out _))
            {
                FallbackCount++;
                // Clean safe fallback: single staggered horizontal brick on the opposite side of the last formation.
                BrickFormationStyle safeStyle = _lastStyle == BrickFormationStyle.LeftHorizontal
                    ? BrickFormationStyle.RightHorizontal
                    : BrickFormationStyle.LeftHorizontal;
                data = BuildSafeFallback(safeStyle, score, level, cols, halfW, colW, thickness, spacing, themeIndex);
            }

            _lastStyle = data.style;
            _lastSignature = data.signature;
            _pendingPassageX = data.nextPassageCenterX;
            _hasPendingPassage = true;
            _nextY += data.verticalSpacing;
            _formationIndex++;
            return data;
        }

        private BrickFormationStyle ChooseStaggeredStyle(int level, in BrickLevelRule rule, int score)
        {
            // Level 1 (Score 0–2): super clean staggered introduction — Left -> Right -> Wide Asymmetric Split.
            if (level == 1 && _formationIndex < 3)
            {
                switch (_formationIndex)
                {
                    case 0: return BrickFormationStyle.LeftHorizontal;
                    case 1: return BrickFormationStyle.RightHorizontal;
                    default: return BrickFormationStyle.SplitAsymmetric;
                }
            }

            // Build eligible staggered styles that honor the incoming corridor side (_pendingPassageX)
            // while never repeating the immediately previous style.
            BrickFormationStyle[] pool = new BrickFormationStyle[5];
            int count = 0;

            void AddIfDistinct(BrickFormationStyle s)
            {
                if (s != _lastStyle) pool[count++] = s;
            }

            bool incomingLeft = _hasPendingPassage && _pendingPassageX < -0.15f;
            bool incomingRight = _hasPendingPassage && _pendingPassageX > 0.15f;

            // LeftHorizontal opens on the RIGHT; RightHorizontal opens on the LEFT.
            if (!incomingLeft) AddIfDistinct(BrickFormationStyle.LeftHorizontal);
            if (!incomingRight) AddIfDistinct(BrickFormationStyle.RightHorizontal);
            // Keep Level 2–3 CenterHorizontal transitions smooth (only pick when incoming corridor isn't far opposite).
            if (rule.allowCenterBricks && (!incomingLeft || !incomingRight)) AddIfDistinct(BrickFormationStyle.CenterHorizontal);
            AddIfDistinct(BrickFormationStyle.SplitAsymmetric);
            if (level >= 5 && score >= 11) AddIfDistinct(BrickFormationStyle.ThreeSection);

            if (count == 0) return incomingLeft ? BrickFormationStyle.RightHorizontal : BrickFormationStyle.LeftHorizontal;
            return pool[_rng.Next(0, count)];
        }

        private BrickFormationData BuildFormation(
            BrickFormationStyle style,
            int score,
            int level,
            in BrickLevelRule rule,
            in DifficultyProfile profile,
            int cols,
            float halfW,
            float colW,
            float thickness,
            float spacing,
            int themeIndex,
            in PatternValidator.ValidationContext valCtx)
        {
            float targetPassage = Mathf.Clamp(
                Mathf.Lerp(rule.maxPassageFraction, rule.minPassageFraction, Next01()) * _patternConfig.playfieldWidth,
                valCtx.minPassageWidth,
                _patternConfig.playfieldWidth * 0.72f);

            BrickFormationData f = new BrickFormationData
            {
                formationId = _nextFormationId++,
                formationIndex = _formationIndex,
                score = score,
                level = level,
                style = style,
                worldY = _nextY,
                playfieldHalfWidth = halfW,
                verticalSpacing = spacing,
                horizontalThickness = thickness,
                themeIndex = themeIndex,
                colliderInset = _patternConfig.colliderInset
            };

            // Compute varied rectangular brick width on the virtual grid while honoring the level's generous passage width.
            int minSpan = _patternConfig.minHorizontalWidthColumns;
            int maxSpan = rule.allowAlternatingWidths ? Mathf.Min(cols - 3, _patternConfig.maxHorizontalWidthColumns) : Mathf.Min(cols - 4, 3);
            if (maxSpan < minSpan) maxSpan = minSpan;
            int chosenSpan = _rng.Next(minSpan, maxSpan + 1);
            if (chosenSpan == _lastPrimaryColumn && maxSpan > minSpan)
            {
                chosenSpan = minSpan + ((chosenSpan - minSpan + 1) % (maxSpan - minSpan + 1));
            }
            _lastPrimaryColumn = chosenSpan;

            float maxWidthForLevel = Mathf.Max(1.35f, _patternConfig.playfieldWidth - rule.minPassageFraction * _patternConfig.playfieldWidth);
            float brickWidth = Mathf.Clamp(chosenSpan * colW, 1.25f, Mathf.Min(maxWidthForLevel, halfW * 2f - valCtx.minPassageWidth - 0.15f));

            switch (style)
            {
                case BrickFormationStyle.LeftHorizontal:
                {
                    float rightEdge = -halfW + brickWidth;
                    f.leftRect = MakeHorizontalSlot(
                        localCenter: new Vector2(-halfW + brickWidth * 0.5f, 0f),
                        width: brickWidth, thickness: thickness,
                        startCol: 0, colSpan: chosenSpan,
                        anchorLeft: true, anchorRight: false, themeIndex: themeIndex);
                    f.safePassageWidth = halfW - rightEdge;
                    f.safePassageCenterX = (rightEdge + halfW) * 0.5f;
                    break;
                }

                case BrickFormationStyle.RightHorizontal:
                {
                    float leftEdge = halfW - brickWidth;
                    f.rightRect = MakeHorizontalSlot(
                        localCenter: new Vector2(halfW - brickWidth * 0.5f, 0f),
                        width: brickWidth, thickness: thickness,
                        startCol: cols - chosenSpan, colSpan: chosenSpan,
                        anchorLeft: false, anchorRight: true, themeIndex: themeIndex);
                    f.safePassageWidth = leftEdge + halfW;
                    f.safePassageCenterX = (-halfW + leftEdge) * 0.5f;
                    break;
                }

                case BrickFormationStyle.CenterHorizontal:
                {
                    float maxCenterW = level <= 6 ? 1.18f : 1.65f;
                    float minCenterW = level <= 6 ? 0.90f : 1.20f;
                    float centerW = Mathf.Clamp(Range(minCenterW, maxCenterW), 0.88f, 1.70f);
                    // Put the center brick slightly opposite the incoming side so BOTH sides stay open and the primary side is generously wide.
                    float maxOffset = Mathf.Max(0.25f, halfW - centerW * 0.5f - 1.55f);
                    float brickSide = _hasPendingPassage ? (_pendingPassageX >= 0f ? -1f : 1f) : (Next01() < 0.5f ? -1f : 1f);
                    float centerX = brickSide * Range(0.38f, Mathf.Min(0.68f, maxOffset));
                    float cLeft = centerX - centerW * 0.5f;
                    float cRight = centerX + centerW * 0.5f;
                    int startCol = Mathf.Clamp(Mathf.RoundToInt((cLeft + halfW) / colW), 1, cols - 2);
                    int span = Mathf.Max(2, Mathf.RoundToInt(centerW / colW));

                    f.centerRect = MakeHorizontalSlot(
                        localCenter: new Vector2(centerX, 0f),
                        width: centerW, thickness: thickness,
                        startCol: startCol, colSpan: span,
                        anchorLeft: false, anchorRight: false, themeIndex: themeIndex);

                    float leftRoom = cLeft + halfW;
                    float rightRoom = halfW - cRight;
                    if (leftRoom >= rightRoom)
                    {
                        f.safePassageWidth = leftRoom;
                        f.safePassageCenterX = (-halfW + cLeft) * 0.5f;
                    }
                    else
                    {
                        f.safePassageWidth = rightRoom;
                        f.safePassageCenterX = (cRight + halfW) * 0.5f;
                    }
                    break;
                }

                case BrickFormationStyle.ThreeSection:
                {
                    // Three separated horizontal sections (Left stub + Center section + Right stub) leaving 2 safe gaps.
                    float primaryW = Mathf.Clamp(targetPassage, 2.25f, 2.65f);
                    int primarySide = (_hasPendingPassage && _pendingPassageX < 0f) ? -1 : 1;
                    float centerW = Range(0.50f, 0.72f);
                    float primaryCenter = primarySide * Mathf.Clamp(halfW - 0.52f - primaryW * 0.5f, 0.75f, 1.08f);
                    float gl = primaryCenter - primaryW * 0.5f;
                    float gr = primaryCenter + primaryW * 0.5f;
                    float centerX = primarySide < 0 ? (gr + centerW * 0.5f) : (gl - centerW * 0.5f);

                    float leftEdge = primarySide < 0 ? gl : -halfW + 0.50f;
                    float rightEdge = primarySide < 0 ? halfW - 0.50f : gr;
                    float leftW = Mathf.Max(0.45f, leftEdge + halfW);
                    float rightW = Mathf.Max(0.45f, halfW - rightEdge);

                    f.leftRect = MakeHorizontalSlot(new Vector2(-halfW + leftW * 0.5f, 0f), leftW, thickness,
                        0, Mathf.Max(1, Mathf.RoundToInt(leftW / colW)), true, false, themeIndex);
                    f.centerRect = MakeHorizontalSlot(new Vector2(centerX, 0f), centerW, thickness,
                        Mathf.Clamp(Mathf.RoundToInt((centerX - centerW * 0.5f + halfW) / colW), 1, cols - 2), 1, false, false, themeIndex);
                    f.rightRect = MakeHorizontalSlot(new Vector2(halfW - rightW * 0.5f, 0f), rightW, thickness,
                        cols - Mathf.Max(1, Mathf.RoundToInt(rightW / colW)), Mathf.Max(1, Mathf.RoundToInt(rightW / colW)), false, true, themeIndex);

                    f.safePassageWidth = primaryW;
                    f.safePassageCenterX = primaryCenter;
                    break;
                }

                case BrickFormationStyle.SplitAsymmetric:
                default:
                {
                    float gapW = Mathf.Clamp(targetPassage, valCtx.minPassageWidth + 0.15f, halfW * 2f - 1.10f);
                    float maxCenter = Mathf.Max(0.15f, halfW - 0.52f - gapW * 0.5f);
                    float desiredCenter;
                    if (_hasPendingPassage)
                    {
                        float maxShift = valCtx.maxPathSlope * spacing;
                        // Stay smoothly aligned with the incoming corridor while varying width & side offset.
                        desiredCenter = Mathf.Clamp(_pendingPassageX + Range(-0.22f, 0.22f), -maxCenter, maxCenter);
                        desiredCenter = Mathf.Clamp(desiredCenter, _pendingPassageX - maxShift, _pendingPassageX + maxShift);
                    }
                    else
                    {
                        desiredCenter = (Next01() < 0.5f ? -1f : 1f) * maxCenter * Range(0.45f, 0.85f);
                    }

                    desiredCenter = Mathf.Clamp(desiredCenter, -maxCenter, maxCenter);
                    float gl = desiredCenter - gapW * 0.5f;
                    float gr = desiredCenter + gapW * 0.5f;
                    float leftW = Mathf.Max(0.48f, gl + halfW);
                    float rightW = Mathf.Max(0.48f, halfW - gr);

                    f.leftRect = MakeHorizontalSlot(new Vector2(-halfW + leftW * 0.5f, 0f), leftW, thickness,
                        0, Mathf.Max(1, Mathf.RoundToInt(leftW / colW)), true, false, themeIndex);
                    f.rightRect = MakeHorizontalSlot(new Vector2(halfW - rightW * 0.5f, 0f), rightW, thickness,
                        cols - Mathf.Max(1, Mathf.RoundToInt(rightW / colW)), Mathf.Max(1, Mathf.RoundToInt(rightW / colW)), false, true, themeIndex);

                    f.safePassageWidth = gapW;
                    f.safePassageCenterX = desiredCenter;
                    break;
                }
            }

            // Optional horizontal bar drift at Level 11+ (Score 41+) when plenty of passage headroom exists.
            if (rule.allowMovingRectangles && score >= DifficultyConfig.ScoreIntermediateStart &&
                style == BrickFormationStyle.SplitAsymmetric && Next01() < 0.40f)
            {
                float maxSafeAmp = Mathf.Min(0.24f, (f.safePassageWidth - (valCtx.minPassageWidth + 0.16f)) * 0.5f);
                if (maxSafeAmp >= 0.10f)
                {
                    float amp = Range(0.10f, maxSafeAmp);
                    float speed = Mathf.Min(Mathf.Max(0.45f, profile.brickDriftSpeed * 0.80f), (valCtx.maxObstacleLinearSpeed * 0.70f) / amp);
                    float phase = _formationIndex * 0.95f;
                    ApplyBarDrift(ref f.leftRect, speed, amp, phase, profile.allowDynamicTiming);
                    ApplyBarDrift(ref f.rightRect, speed, amp, phase, profile.allowDynamicTiming);
                }
            }

            // Predict next formation's staggered passage X on the opposite side (within slope bounds).
            float nextMaxShift = valCtx.maxPathSlope * spacing * 0.85f;
            float nextTarget = f.safePassageCenterX >= 0f ? -Range(0.45f, 1.35f) : Range(0.45f, 1.35f);
            f.nextPassageCenterX = Mathf.Clamp(nextTarget, f.safePassageCenterX - nextMaxShift, f.safePassageCenterX + nextMaxShift);
            f.nextPassageCenterX = Mathf.Clamp(f.nextPassageCenterX, -halfW + 1.15f, halfW - 1.15f);

            // Place compact small square obstacles neatly on virtual sub-rows between horizontal formations.
            PlaceBetweenFormationSquares(ref f, rule, profile, cols, halfW, colW, valCtx);

            f.signature = ComputeSignature(f);
            return f;
        }

        private void PlaceBetweenFormationSquares(
            ref BrickFormationData f,
            in BrickLevelRule rule,
            in DifficultyProfile profile,
            int cols,
            float halfW,
            float colW,
            in PatternValidator.ValidationContext valCtx)
        {
            if (!rule.allowSmallSquares) return;

            float sqSize = _patternConfig.smallSquareSize;
            float barHalf = f.horizontalThickness * 0.5f;
            float minClear = valCtx.minVerticalClearance + sqSize * 0.5f + 0.04f;
            float lowY = barHalf + minClear;
            float highY = f.verticalSpacing - barHalf - minClear;
            if (highY < lowY) return;

            float midY = (lowY + highY) * 0.5f;
            int squareTheme = (f.themeIndex + 2) % 3; // Complementary pastel colour (e.g., Blue on Purple, Purple on Mint)

            bool canMove = rule.allowMovingSquares && profile.brickDriftSpeed > 0.001f;
            bool canDisappear = rule.allowDisappearing && profile.disappearingChance > 0.01f;
            float driftSpeed = canMove ? profile.brickDriftSpeed : 0f;
            float driftAmp = canMove ? profile.brickDriftAmplitude : 0f;

            bool wantsDual = rule.allowDualSquares && (highY - lowY >= valCtx.minVerticalClearance + sqSize + 0.06f) && Next01() < 0.65f;
            if (wantsDual)
            {
                int side = PickRoomierSide(f, lowY, halfW);
                f.squareLower = BuildSquareOnGrid(f, lowY, side, sqSize, squareTheme, cols, halfW, colW, valCtx,
                    driftSpeed, driftAmp, _formationIndex * 1.1f, canDisappear && Next01() < profile.disappearingChance, profile.allowDynamicTiming);
                f.squareUpper = BuildSquareOnGrid(f, highY, -side, sqSize, f.themeIndex, cols, halfW, colW, valCtx,
                    profile.allowMultipleMoving ? driftSpeed * 0.85f : 0f,
                    profile.allowMultipleMoving ? driftAmp * 0.85f : 0f,
                    _formationIndex * 1.1f + Mathf.PI * 0.65f,
                    canDisappear && Next01() < profile.disappearingChance * 0.8f, profile.allowDynamicTiming);
            }
            else
            {
                // Single small square obstacle placed cleanly at varied vertical sub-row & horizontal grid column.
                float y = Mathf.Lerp(lowY, highY, Range(0.25f, 0.75f));
                int side = PickRoomierSide(f, y, halfW);
                f.squareLower = BuildSquareOnGrid(f, y, side, sqSize, squareTheme, cols, halfW, colW, valCtx,
                    driftSpeed, driftAmp, _formationIndex * 1.1f, canDisappear && Next01() < profile.disappearingChance, profile.allowDynamicTiming);
            }
        }

        private BrickPlacementSlot BuildSquareOnGrid(
            in BrickFormationData f,
            float rowY,
            int side,
            float sqSize,
            int themeIndex,
            int cols,
            float halfW,
            float colW,
            in PatternValidator.ValidationContext valCtx,
            float driftSpeed,
            float driftAmp,
            float phase,
            bool blink,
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
            float amp = driftSpeed > 0.001f ? Mathf.Min(driftAmp, room * 0.45f) : 0f;
            bool moving = driftSpeed > 0.001f && amp > 0.03f;

            // Snap center cleanly near a virtual grid column inside the safe region so squares look structured, not random scatter.
            float rawX = Mathf.Lerp(rMin + amp, rMax - amp, Range(0.20f, 0.80f));
            int col = Mathf.Clamp(Mathf.RoundToInt((rawX + halfW) / colW - 0.5f), 0, cols - 1);
            float snappedX = Mathf.Clamp(-halfW + (col + 0.5f) * colW, rMin + amp, rMax - amp);

            return new BrickPlacementSlot
            {
                active = true,
                type = BrickObstacleType.SmallSquare,
                localCenter = new Vector2(snappedX, rowY),
                size = new Vector2(sqSize, sqSize),
                startColumn = col,
                columnSpan = 1,
                themeIndex = themeIndex,
                driftSpeed = moving ? driftSpeed : 0f,
                driftAmplitude = moving ? amp : 0f,
                driftPhase = phase,
                minLocalX = rMin,
                maxLocalX = rMax,
                blinkPeriod = blink ? Range(2.6f, 3.4f) : 0f,
                blinkDutyCycle = 0.58f,
                blinkPhase = blink ? Range(0f, 2.5f) : 0f,
                rotationSpeedDeg = 0f,
                dynamicTiming = moving && dynamicTiming
            };
        }

        private BrickFormationData BuildSafeFallback(
            BrickFormationStyle style, int score, int level, int cols, float halfW, float colW, float thickness, float spacing, int themeIndex)
        {
            float width = Mathf.Clamp(2.2f, 1.4f, halfW * 2f - 2.6f);
            BrickFormationData f = new BrickFormationData
            {
                formationId = _nextFormationId++,
                formationIndex = _formationIndex,
                score = score,
                level = level,
                style = style,
                worldY = _nextY,
                playfieldHalfWidth = halfW,
                verticalSpacing = spacing,
                horizontalThickness = thickness,
                themeIndex = themeIndex,
                colliderInset = _patternConfig.colliderInset
            };

            if (style == BrickFormationStyle.LeftHorizontal)
            {
                float rightEdge = -halfW + width;
                f.leftRect = MakeHorizontalSlot(new Vector2(-halfW + width * 0.5f, 0f), width, thickness, 0, 3, true, false, themeIndex);
                f.safePassageWidth = halfW - rightEdge;
                f.safePassageCenterX = (rightEdge + halfW) * 0.5f;
                f.nextPassageCenterX = -0.8f;
            }
            else
            {
                float leftEdge = halfW - width;
                f.rightRect = MakeHorizontalSlot(new Vector2(halfW - width * 0.5f, 0f), width, thickness, cols - 3, 3, false, true, themeIndex);
                f.safePassageWidth = leftEdge + halfW;
                f.safePassageCenterX = (-halfW + leftEdge) * 0.5f;
                f.nextPassageCenterX = 0.8f;
            }

            f.signature = ComputeSignature(f);
            return f;
        }

        private static BrickPlacementSlot MakeHorizontalSlot(
            Vector2 localCenter, float width, float thickness, int startCol, int colSpan, bool anchorLeft, bool anchorRight, int themeIndex)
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
                themeIndex = themeIndex,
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

        private static int PickRoomierSide(in BrickFormationData f, float rowY, float halfW)
        {
            float cx = PatternValidator.CorridorX(f, rowY);
            float leftRoom = cx + halfW;
            float rightRoom = halfW - cx;
            return leftRoom >= rightRoom ? -1 : 1;
        }

        private static bool TryComputeSafeRegionX(
            in BrickFormationData f, float rowY, int side, float halfSq, float halfW, float corridorHalf, out float min, out float max)
        {
            float p0 = PatternValidator.CorridorX(f, rowY - halfSq);
            float p1 = PatternValidator.CorridorX(f, rowY + halfSq);
            float pMin = Mathf.Min(p0, p1);
            float pMax = Mathf.Max(p0, p1);
            float edge = halfW - halfSq - 0.04f;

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

            return max - min >= 0.08f;
        }

        private static int ComputeSignature(in BrickFormationData f)
        {
            int sig = (int)f.style;
            sig = (sig << 3) | (Mathf.Clamp(f.leftRect.columnSpan + f.rightRect.columnSpan + f.centerRect.columnSpan, 0, 7));
            sig = (sig << 2) | (f.safePassageCenterX < -0.25f ? 0 : (f.safePassageCenterX > 0.25f ? 2 : 1));
            sig = (sig << 2) | f.ActiveSquareCount;
            sig = (sig << 2) | (f.themeIndex & 3);
            return sig;
        }

        /// <summary>
        /// Converts a <see cref="BrickFormationData"/> into a runtime <see cref="GateLayout"/> so
        /// <see cref="ObstacleGate"/>, <see cref="PlayerPhysics"/>, and <see cref="AutoPilot"/> consume
        /// reference-accurate staggered formations directly with zero duplication.
        /// </summary>
        public static GateLayout ToGateLayout(in BrickFormationData f, BrickPatternConfig patternConfig)
        {
            Color mainColor = patternConfig != null ? patternConfig.GetThemeColor(f.themeIndex) : new Color(0.78f, 0.58f, 0.77f, 1f);
            Color blueColor = patternConfig != null ? patternConfig.pastelBlue : new Color(0.541f, 0.706f, 0.973f, 1f);

            GateLayout g = new GateLayout
            {
                gateId = f.formationId,
                gateIndex = f.formationIndex,
                patternIndex = f.formationIndex,
                arrangementSignature = f.signature,
                arrangementName = $"Level {f.level} · {f.style}",
                worldY = f.worldY,
                playfieldHalfWidth = f.playfieldHalfWidth,
                gapCenterX = f.safePassageCenterX,
                gapWidth = f.safePassageWidth,
                barHeight = f.horizontalThickness,
                leftBarHeight = f.horizontalThickness,
                rightBarHeight = f.horizontalThickness,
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
                color = mainColor,
                smallBlueColor = blueColor,
                themeIndex = f.themeIndex,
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
                themeIndexOverride = sq.themeIndex
            };
        }

        private float Next01() => (float)_rng.NextDouble();
        private float Range(float a, float b) => a + (b - a) * Next01();
    }
}
