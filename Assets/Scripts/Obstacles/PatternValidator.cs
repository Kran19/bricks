using System.Collections.Generic;
using UnityEngine;

namespace AmazingBricks
{
    /// <summary>
    /// Mathematical safe-passage and survival validator for <see cref="BrickFormationData"/>.
    /// Verifies all 7 placement guarantees:
    /// 1) minimum passage width, 2) player collision radius, 3) player movement speed,
    /// 4) vertical distance between formations, 5) reaction time, 6) available left/right escape movement,
    /// and 7) zero collision overlap between bricks + exhaustive BFS reachability.
    /// </summary>
    public static class PatternValidator
    {
        public enum ValidationError
        {
            None = 0,
            PassageTooNarrow = 1,
            FormationBlocked = 2,
            DistanceTooTight = 3,
            InsufficientReactionTime = 4,
            BrickOverlap = 5,
            SquareInCorridor = 6,
            SquareTooCloseToBar = 7,
            SquareOutsidePlayfield = 8,
            ObstacleSpeedTooHigh = 9,
            NoEscapeRoute = 10,
            PathTooSteep = 11
        }

        public struct ValidationContext
        {
            public float playfieldHalfWidth;
            public float playerRadius;
            public float corridorTolerance;
            public float maxPathSlope;
            public float minPassageWidth;
            public float safetyMargin;
            public float minVerticalClearance;
            public float minReactionTime;
            public float maxObstacleLinearSpeed;
            public float visibleAbovePlayer;
            public float fastTapInterval;
            public JumpKinematics kinematics;

            public float CorridorHalfWidth => playerRadius + corridorTolerance;

            public static ValidationContext Create(GameConfig gameConfig, BrickPatternConfig patternConfig, float speedMultiplier = 1f)
            {
                float ortho = gameConfig != null ? gameConfig.baseOrthographicSize : 5f;
                float offset = gameConfig != null ? gameConfig.cameraFollowOffsetY : 1.4f;
                float playerHalf = gameConfig != null ? gameConfig.PlayerCollisionHalfExtent : 0.232f;

                return new ValidationContext
                {
                    playfieldHalfWidth = patternConfig != null ? patternConfig.PlayfieldHalfWidth : (gameConfig != null ? gameConfig.PlayfieldHalfWidth : 2.8125f),
                    playerRadius = playerHalf,
                    corridorTolerance = gameConfig != null ? gameConfig.corridorTolerance : 0.36f,
                    maxPathSlope = patternConfig != null ? patternConfig.maxPathSlope : 0.65f,
                    minPassageWidth = patternConfig != null ? patternConfig.minSafePassageWidth : 2.00f,
                    safetyMargin = patternConfig != null ? patternConfig.safetyMargin : 0.14f,
                    minVerticalClearance = patternConfig != null ? patternConfig.minVerticalClearance : 0.68f,
                    minReactionTime = patternConfig != null ? patternConfig.minReactionTime : 0.52f,
                    maxObstacleLinearSpeed = patternConfig != null ? patternConfig.maxObstacleLinearSpeed : 0.65f,
                    visibleAbovePlayer = ortho + offset - playerHalf,
                    fastTapInterval = gameConfig != null ? gameConfig.fastTapInterval : 0.12f,
                    kinematics = JumpKinematics.FromConfig(gameConfig, speedMultiplier)
                };
            }
        }

        /// <summary>Runs the full 7-point mathematical safe-passage check on a generated formation.</summary>
        public static bool ValidateFormation(in BrickFormationData f, in ValidationContext ctx, out ValidationError error)
        {
            error = ValidationError.None;

            // 1 & 2. Minimum passage width relative to player collision radius & jump kinematics.
            float maxBarAmp = MaxHorizontalBarAmplitude(f);
            float effectivePassage = f.safePassageWidth - 2f * maxBarAmp;
            float crossDx = ctx.kinematics.HorizontalTravelThroughBand(f.horizontalThickness + 2f * ctx.playerRadius);
            float requiredMin = Mathf.Max(ctx.minPassageWidth * 0.85f,
                Mathf.Min(2f * ctx.playerRadius + crossDx, 2f * ctx.CorridorHalfWidth) + ctx.safetyMargin);
            if (effectivePassage < requiredMin)
            {
                error = ValidationError.PassageTooNarrow;
                return false;
            }

            // Ensure formation is never completely blocked: safe passage center must clear all active horizontal bricks.
            if (PassageCenterBlocked(f, ctx.playerRadius + ctx.safetyMargin * 0.5f))
            {
                error = ValidationError.FormationBlocked;
                return false;
            }

            // 3. Corridor slope between consecutive formations must stay comfortably reachable.
            if (f.verticalSpacing > 0.01f &&
                Mathf.Abs(f.nextPassageCenterX - f.safePassageCenterX) > ctx.maxPathSlope * f.verticalSpacing + 0.001f)
            {
                error = ValidationError.PathTooSteep;
                return false;
            }

            // 4. Vertical distance between formations.
            float minSpacing = Mathf.Max(3.8f, f.horizontalThickness + 2f * ctx.playerRadius + 2.4f);
            if (f.verticalSpacing < minSpacing)
            {
                error = ValidationError.DistanceTooTight;
                return false;
            }

            // 5. Reaction time for player speed.
            float climb = Mathf.Max(0.01f, ctx.kinematics.ClimbSpeed(ctx.fastTapInterval > 0.01f ? ctx.fastTapInterval : 0.12f));
            float reactionWindow = (ctx.visibleAbovePlayer > 0.5f ? ctx.visibleAbovePlayer : 6.1f) / climb;
            if (reactionWindow < ctx.minReactionTime - 0.01f)
            {
                error = ValidationError.InsufficientReactionTime;
                return false;
            }

            // 6. Obstacle movement speed bounds.
            if (!CheckSlotSpeed(f.leftRect, ctx.maxObstacleLinearSpeed) ||
                !CheckSlotSpeed(f.rightRect, ctx.maxObstacleLinearSpeed) ||
                !CheckSlotSpeed(f.centerRect, ctx.maxObstacleLinearSpeed) ||
                !CheckSlotSpeed(f.squareLower, ctx.maxObstacleLinearSpeed) ||
                !CheckSlotSpeed(f.squareUpper, ctx.maxObstacleLinearSpeed))
            {
                error = ValidationError.ObstacleSpeedTooHigh;
                return false;
            }

            // 7. Zero collision overlap between any active bricks + safe square placement between formations.
            if (HasAnyBrickOverlap(f))
            {
                error = ValidationError.BrickOverlap;
                return false;
            }

            if (!ValidateSquareSlot(f.squareLower, f, ctx, out error) ||
                !ValidateSquareSlot(f.squareUpper, f, ctx, out error))
            {
                return false;
            }

            if (f.squareLower.active && f.squareUpper.active)
            {
                float dy = Mathf.Abs(f.squareUpper.localCenter.y - f.squareLower.localCenter.y);
                float combinedHalfH = f.squareLower.EffectiveHalfHeight + f.squareUpper.EffectiveHalfHeight;
                if (dy > 0.001f && dy - combinedHalfH < ctx.minVerticalClearance - 0.05f)
                {
                    error = ValidationError.BrickOverlap;
                    return false;
                }
            }

            // 6b. Available left & right jump escape check from the safe passage entry.
            if (!HasValidEscapeDirection(f, ctx))
            {
                error = ValidationError.NoEscapeRoute;
                return false;
            }

            return true;
        }

        public static float CorridorX(in BrickFormationData f, float localY)
        {
            float t = f.verticalSpacing > 0.001f ? Mathf.Clamp01(localY / f.verticalSpacing) : 0f;
            return Mathf.Lerp(f.safePassageCenterX, f.nextPassageCenterX, t);
        }

        private static float MaxHorizontalBarAmplitude(in BrickFormationData f)
        {
            float a = 0f;
            if (f.leftRect.active) a = Mathf.Max(a, f.leftRect.driftAmplitude);
            if (f.rightRect.active) a = Mathf.Max(a, f.rightRect.driftAmplitude);
            if (f.centerRect.active) a = Mathf.Max(a, f.centerRect.driftAmplitude);
            return a;
        }

        private static bool CheckSlotSpeed(in BrickPlacementSlot s, float maxLinearSpeed)
        {
            if (!s.active) return true;
            return s.driftSpeed * s.driftAmplitude <= maxLinearSpeed + 0.001f;
        }

        private static bool PassageCenterBlocked(in BrickFormationData f, float clearanceHalf)
        {
            float px = f.safePassageCenterX;
            return OverlapsX(f.leftRect, px, clearanceHalf) ||
                   OverlapsX(f.rightRect, px, clearanceHalf) ||
                   OverlapsX(f.centerRect, px, clearanceHalf);
        }

        private static bool OverlapsX(in BrickPlacementSlot s, float x, float half)
        {
            if (!s.active) return false;
            SweptBounds(s, out float minX, out float maxX, out _, out _);
            return x + half > minX + 0.001f && x - half < maxX - 0.001f;
        }

        private static bool HasAnyBrickOverlap(in BrickFormationData f)
        {
            if (SlotsOverlap(f.leftRect, f.rightRect)) return true;
            if (SlotsOverlap(f.leftRect, f.centerRect)) return true;
            if (SlotsOverlap(f.rightRect, f.centerRect)) return true;
            if (SlotsOverlap(f.squareLower, f.squareUpper)) return true;
            if (SlotsOverlap(f.squareLower, f.leftRect) || SlotsOverlap(f.squareLower, f.rightRect) || SlotsOverlap(f.squareLower, f.centerRect)) return true;
            if (SlotsOverlap(f.squareUpper, f.leftRect) || SlotsOverlap(f.squareUpper, f.rightRect) || SlotsOverlap(f.squareUpper, f.centerRect)) return true;
            return false;
        }

        private static bool SlotsOverlap(in BrickPlacementSlot a, in BrickPlacementSlot b)
        {
            if (!a.active || !b.active) return false;
            SweptBounds(a, out float ax0, out float ax1, out float ay0, out float ay1);
            SweptBounds(b, out float bx0, out float bx1, out float by0, out float by1);
            return ax1 > bx0 + 0.001f && ax0 < bx1 - 0.001f && ay1 > by0 + 0.001f && ay0 < by1 - 0.001f;
        }

        private static bool ValidateSquareSlot(in BrickPlacementSlot sq, in BrickFormationData f, in ValidationContext ctx, out ValidationError error)
        {
            error = ValidationError.None;
            if (!sq.active) return true;

            SweptBounds(sq, out float left, out float right, out float bot, out float top);
            if (left < -ctx.playfieldHalfWidth - 0.001f || right > ctx.playfieldHalfWidth + 0.001f)
            {
                error = ValidationError.SquareOutsidePlayfield;
                return false;
            }

            float p0 = CorridorX(f, bot);
            float p1 = CorridorX(f, top);
            float cMin = Mathf.Min(p0, p1) - ctx.CorridorHalfWidth;
            float cMax = Mathf.Max(p0, p1) + ctx.CorridorHalfWidth;
            if (right > cMin + 0.001f && left < cMax - 0.001f)
            {
                error = ValidationError.SquareInCorridor;
                return false;
            }

            float barMaxOffset = Mathf.Max(
                f.leftRect.active ? Mathf.Abs(f.leftRect.localCenter.y) : 0f,
                f.rightRect.active ? Mathf.Abs(f.rightRect.localCenter.y) : 0f);
            float barHalf = f.horizontalThickness * 0.5f + barMaxOffset;
            float below = bot - barHalf;
            float above = (f.verticalSpacing - barHalf) - top;
            if (below < ctx.minVerticalClearance - 0.05f || above < ctx.minVerticalClearance - 0.05f)
            {
                error = ValidationError.SquareTooCloseToBar;
                return false;
            }

            return true;
        }

        private static bool HasValidEscapeDirection(in BrickFormationData f, in ValidationContext ctx)
        {
            float r = ctx.playerRadius;
            float barMaxOffset = Mathf.Max(
                f.leftRect.active ? Mathf.Abs(f.leftRect.localCenter.y) : 0f,
                f.rightRect.active ? Mathf.Abs(f.rightRect.localCenter.y) : 0f);
            float barHalf = f.horizontalThickness * 0.5f + barMaxOffset;
            float wallLimit = ctx.playfieldHalfWidth - r;
            JumpKinematics k = ctx.kinematics;

            for (int dir = -1; dir <= 1; dir += 2)
            {
                float x = f.safePassageCenterX;
                float y = -barHalf - r - 0.02f;
                float vx = dir * k.horizontalSpeed;
                float vy = k.verticalSpeed;
                bool hit = false;
                bool cleared = false;

                const float dt = 0.008f;
                for (int step = 0; step < 64; step++)
                {
                    vy = Mathf.Max(vy - k.gravity * dt, -k.maxFallSpeed);
                    x += vx * dt;
                    y += vy * dt;
                    if (x < -wallLimit) { x = -wallLimit; if (vx < 0f) vx = -vx * 0.35f; }
                    else if (x > wallLimit) { x = wallLimit; if (vx > 0f) vx = -vx * 0.35f; }

                    if (HitsSlot(f.leftRect, x, y, r) ||
                        HitsSlot(f.rightRect, x, y, r) ||
                        HitsSlot(f.centerRect, x, y, r) ||
                        HitsSlot(f.squareLower, x, y, r) ||
                        HitsSlot(f.squareUpper, x, y, r))
                    {
                        hit = true;
                        break;
                    }

                    if (y - r > barHalf)
                    {
                        cleared = true;
                        break;
                    }
                }

                if (!hit && cleared) return true;
            }

            return false;
        }

        private static bool HitsSlot(in BrickPlacementSlot s, float x, float y, float r)
        {
            if (!s.active) return false;
            SweptBounds(s, out float x0, out float x1, out float y0, out float y1);
            return x + r > x0 && x - r < x1 && y + r > y0 && y - r < y1;
        }

        public static void SweptBounds(in BrickPlacementSlot s, out float minX, out float maxX, out float minY, out float maxY)
        {
            float hw = s.EffectiveHalfWidth;
            float hh = s.EffectiveHalfHeight;
            float amp = Mathf.Max(0f, s.driftAmplitude);
            float cxMin = amp > 0f ? Mathf.Max(s.minLocalX, s.localCenter.x - amp) : s.localCenter.x;
            float cxMax = amp > 0f ? Mathf.Min(s.maxLocalX, s.localCenter.x + amp) : s.localCenter.x;
            minX = cxMin - hw;
            maxX = cxMax + hw;
            minY = s.localCenter.y - hh;
            maxY = s.localCenter.y + hh;
        }

        /// <summary>
        /// Exhaustive BFS over human-paced jump sequences proving the player can traverse cleanly from below
        /// <paramref name="current"/> to above <paramref name="next"/> without colliding with any brick.
        /// </summary>
        public static bool IsReachable(in BrickFormationData current, in BrickFormationData next, in ValidationContext ctx, out int expandedNodes)
        {
            var rects = new List<ObstaclePatternValidator.Rect2>(8);
            AppendFormationRects(rects, current);
            AppendFormationRects(rects, next);

            float r = ctx.playerRadius;
            float wallLimit = ctx.playfieldHalfWidth - r;
            float baseY = current.worldY;
            float goalY = next.worldY + next.horizontalThickness * 0.5f + r + 0.02f;

            var visited = new HashSet<long>();
            var frontier = new Queue<(float x, float y, float vx, float vy, float peak, float sinceTap)>();

            float startY = baseY - current.horizontalThickness * 0.5f - r - 0.05f;
            float span = Mathf.Max(0.2f, current.safePassageWidth * 0.35f);
            for (int i = -2; i <= 2; i++)
            {
                float x = Mathf.Clamp(current.safePassageCenterX + i * span * 0.5f, -wallLimit, wallLimit);
                frontier.Enqueue((x, startY, 0f, 0f, startY, 10f));
            }

            const float decisionInterval = 0.06f;
            const int subSteps = 6;
            const float dt = decisionInterval / subSteps;
            const float minTap = 0.12f;
            const float maxDrop = 3.6f;
            const int maxNodes = 350000;
            expandedNodes = 0;

            JumpKinematics k = ctx.kinematics;
            while (frontier.Count > 0 && expandedNodes < maxNodes)
            {
                var n = frontier.Dequeue();
                expandedNodes++;

                for (int opt = 0; opt < 3; opt++)
                {
                    if (opt > 0 && n.sinceTap < minTap) continue;
                    var m = n;
                    if (opt == 1) { m.vx = -k.horizontalSpeed; m.vy = k.verticalSpeed; m.sinceTap = 0f; }
                    else if (opt == 2) { m.vx = k.horizontalSpeed; m.vy = k.verticalSpeed; m.sinceTap = 0f; }

                    bool dead = false;
                    for (int step = 0; step < subSteps; step++)
                    {
                        m.vy = Mathf.Max(m.vy - k.gravity * dt, -k.maxFallSpeed);
                        m.x += m.vx * dt;
                        m.y += m.vy * dt;
                        if (m.x < -wallLimit) { m.x = -wallLimit; if (m.vx < 0f) m.vx = -m.vx * 0.35f; }
                        else if (m.x > wallLimit) { m.x = wallLimit; if (m.vx > 0f) m.vx = -m.vx * 0.35f; }

                        if (m.y > m.peak) m.peak = m.y;
                        if (m.y < m.peak - maxDrop || HitsAny(rects, m.x, m.y, r)) { dead = true; break; }
                        if (m.y >= goalY) return true;
                    }

                    if (dead) continue;
                    m.sinceTap += decisionInterval;

                    long qx = Mathf.RoundToInt(m.x / 0.05f) + 200;
                    long qy = Mathf.RoundToInt((m.y - baseY) / 0.05f) + 400;
                    long qvy = Mathf.RoundToInt(m.vy / 0.5f) + 64;
                    long qvx = Mathf.RoundToInt(m.vx / 0.5f) + 16;
                    long qt = m.sinceTap >= minTap ? 1 : 0;
                    long qp = Mathf.Clamp(Mathf.RoundToInt((m.peak - m.y) / 0.25f), 0, 31);
                    long key = ((((qx * 1024 + qy) * 128 + qvy) * 32 + qvx) * 2 + qt) * 32 + qp;
                    if (visited.Add(key)) frontier.Enqueue(m);
                }
            }

            return false;
        }

        private static void AppendFormationRects(List<ObstaclePatternValidator.Rect2> rects, in BrickFormationData f)
        {
            AppendSlotRect(rects, f.worldY, f.leftRect);
            AppendSlotRect(rects, f.worldY, f.rightRect);
            AppendSlotRect(rects, f.worldY, f.centerRect);
            AppendSlotRect(rects, f.worldY, f.squareLower);
            AppendSlotRect(rects, f.worldY, f.squareUpper);
        }

        private static void AppendSlotRect(List<ObstaclePatternValidator.Rect2> rects, float worldY, in BrickPlacementSlot s)
        {
            if (!s.active) return;
            SweptBounds(s, out float x0, out float x1, out float y0, out float y1);
            if (s.anchorToLeftEdge) x0 -= 10f;
            if (s.anchorToRightEdge) x1 += 10f;
            rects.Add(new ObstaclePatternValidator.Rect2(x0, x1, worldY + y0, worldY + y1));
        }

        private static bool HitsAny(List<ObstaclePatternValidator.Rect2> rects, float x, float y, float r)
        {
            for (int i = 0; i < rects.Count; i++)
            {
                var q = rects[i];
                if (x + r > q.xMin && x - r < q.xMax && y + r > q.yMin && y - r < q.yMax) return true;
            }
            return false;
        }
    }
}
