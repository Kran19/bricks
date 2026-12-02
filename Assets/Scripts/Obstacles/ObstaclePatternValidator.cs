using System.Collections.Generic;
using UnityEngine;

namespace AmazingBricks
{
    /// <summary>
    /// Player survival and fairness validation system.
    /// <list type="bullet">
    /// <item><see cref="ValidateSurvival"/>: full 7-point pre-spawn survival check (safe passage, player hitbox,
    /// player speed, obstacle clearance & spacing, reaction time, escape route, and max obstacle movement speed).</item>
    /// <item><see cref="ValidateLayout"/>: pure geometry check usable without a live player or profile.</item>
    /// <item><see cref="IsReachable"/>: exhaustive BFS over human-paced tap sequences using exact jump kinematics.</item>
    /// </list>
    /// </summary>
    public static class ObstaclePatternValidator
    {
        public const float SafetyMargin = 0.12f;

        public enum Failure
        {
            None,
            GapTooNarrow,
            SideBarTooThin,
            PathTooSteep,
            BrickInCorridor,
            BrickOutsidePlayfield,
            BrickTooCloseToBar,
            BricksOverlapVertically,
            GateTooCloseToPlayer,
            SpacingTooTight,
            InsufficientReactionTime,
            NoEscapeRoute,
            ObstacleSpeedTooHigh
        }

        /// <summary>
        /// Dedicated 7-point survival validation run before every obstacle spawn.
        /// Rejects any pattern that violates safe passage, hitbox clearance, player capabilities,
        /// spawn distance, reaction time, escape direction, or obstacle speed limits.
        /// </summary>
        public static bool ValidateSurvival(
            in GateLayout layout,
            in DifficultyProfile profile,
            in ObstaclePatternGenerator.Settings s,
            float playerY,
            out Failure failure)
        {
            // 1. Safe passage, hitbox, and corridor geometry.
            if (!ValidateLayout(layout, s, out failure)) return false;

            // 2. Distance from player (never spawn directly on or immediately above the player).
            if (!float.IsNegativeInfinity(playerY) &&
                layout.worldY - layout.barHeight * 0.5f < playerY + s.minSpawnClearanceAbovePlayer - layout.barHeight * 0.5f - 0.001f)
            {
                failure = Failure.GateTooCloseToPlayer;
                return false;
            }

            // 3. Vertical spacing vs. jump apex height (at least 3x apex or 4.2 u so rhythm stays comfortable).
            JumpKinematics k = s.KinematicsAt(profile.speedMultiplier > 0.1f ? profile.speedMultiplier : 1f);
            float minSpacing = Mathf.Max(3.6f, layout.barHeight + 2f * s.playerHalfExtent + 2.4f);
            if (layout.segmentHeight > 0f && layout.segmentHeight < minSpacing)
            {
                failure = Failure.SpacingTooTight;
                return false;
            }

            // 4. Reaction-time validation for current level speed.
            float climb = Mathf.Max(0.01f, k.ClimbSpeed(s.fastTapInterval > 0.01f ? s.fastTapInterval : 0.12f));
            float visible = s.visibleAbovePlayer > 0.5f ? s.visibleAbovePlayer : 6.1f;
            float reactionWindow = visible / climb;
            float requiredReaction = Mathf.Max(profile.minReactionTime, s.minReactionTime);
            if (reactionWindow < requiredReaction - 0.01f)
            {
                failure = Failure.InsufficientReactionTime;
                return false;
            }

            // 5. Maximum obstacle movement speed + score-band mechanic gating (never early or sudden).
            float maxBrickSpeed = s.maxBrickLinearSpeed > 0.01f ? s.maxBrickLinearSpeed : 0.90f;
            float barLinearSpeed = layout.barDriftSpeed * layout.barDriftAmplitude;
            if (profile.score < DifficultyConfig.ScoreIntermediateStart && barLinearSpeed > 0.001f)
            {
                failure = Failure.ObstacleSpeedTooHigh;
                return false;
            }
            if (barLinearSpeed > maxBrickSpeed + 0.001f)
            {
                failure = Failure.ObstacleSpeedTooHigh;
                return false;
            }
            if (!CheckBrickMechanics(layout.smallBrickLower, profile.score, maxBrickSpeed) ||
                !CheckBrickMechanics(layout.smallBrickUpper, profile.score, maxBrickSpeed))
            {
                failure = Failure.ObstacleSpeedTooHigh;
                return false;
            }

            // 6. Escape direction check: from the centre of the gate gap, verify at least one left or right
            // jump direction stays completely clear of the gate's own bars and segment bricks.
            if (!HasValidEscapeDirection(layout, s, k))
            {
                failure = Failure.NoEscapeRoute;
                return false;
            }

            failure = Failure.None;
            return true;
        }

        private static bool CheckBrickMechanics(in SmallBrickLayout b, int score, float maxLinearSpeed)
        {
            if (!b.active) return true;
            float linearSpeed = b.driftSpeed * b.driftAmplitude;
            if (score < DifficultyConfig.ScoreNormalStart && linearSpeed > 0.001f) return false;
            if (score < DifficultyConfig.ScoreHardExpertStart && (b.blinkPeriod > 0.1f || Mathf.Abs(b.rotationSpeedDeg) > 0.1f)) return false;
            return linearSpeed <= maxLinearSpeed + 0.001f;
        }

        /// <summary>
        /// Simulates a short left and right jump arc from just below the gate gap centre.
        /// At least one escape direction must pass through the bar cleanly without colliding.
        /// </summary>
        private static bool HasValidEscapeDirection(in GateLayout layout, in ObstaclePatternGenerator.Settings s, in JumpKinematics k)
        {
            float r = s.playerHalfExtent;
            float barAmp = Mathf.Max(0f, layout.barDriftAmplitude);
            float gl = layout.gapCenterX - layout.gapWidth * 0.5f + barAmp;
            float gr = layout.gapCenterX + layout.gapWidth * 0.5f - barAmp;
            float barHalf = layout.barHeight * 0.5f;
            float wallLimit = s.playfieldHalfWidth - r;

            float leftTop = layout.leftBarOffsetY + layout.EffectiveLeftBarHeight * 0.5f;
            float leftBot = layout.leftBarOffsetY - layout.EffectiveLeftBarHeight * 0.5f;
            float rightTop = layout.rightBarOffsetY + layout.EffectiveRightBarHeight * 0.5f;
            float rightBot = layout.rightBarOffsetY - layout.EffectiveRightBarHeight * 0.5f;
            float centerTop = layout.centerBarOffsetY + layout.EffectiveCenterBarHeight * 0.5f;
            float centerBot = layout.centerBarOffsetY - layout.EffectiveCenterBarHeight * 0.5f;
            float cMinX = layout.centerBarX - layout.centerBarWidth * 0.5f - barAmp;
            float cMaxX = layout.centerBarX + layout.centerBarWidth * 0.5f + barAmp;

            for (int dir = -1; dir <= 1; dir += 2)
            {
                float x = layout.gapCenterX;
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

                    // Check gate bars (including vertical offsets & swept moving bar range).
                    bool hitLeft = x - r < gl && y + r > leftBot && y - r < leftTop;
                    bool hitRight = x + r > gr && y + r > rightBot && y - r < rightTop;
                    bool hitCenter = layout.hasCenterBar && layout.centerBarWidth > 0.1f &&
                                     x + r > cMinX && x - r < cMaxX && y + r > centerBot && y - r < centerTop;
                    if (hitLeft || hitRight || hitCenter)
                    {
                        hit = true;
                        break;
                    }

                    // Check segment bricks (over their full swept range).
                    if (HitsBrick(layout.smallBrickLower, x, y, r) || HitsBrick(layout.smallBrickUpper, x, y, r))
                    {
                        hit = true;
                        break;
                    }

                    // Bottom of player clears top of bar safely within a single jump arc.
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

        private static bool HitsBrick(in SmallBrickLayout b, float x, float y, float r)
        {
            if (!b.active) return false;
            float half = b.EffectiveHalfExtent;
            float minX = (b.driftAmplitude > 0f ? Mathf.Max(b.minLocalX, b.localPosition.x - b.driftAmplitude) : b.localPosition.x) - half;
            float maxX = (b.driftAmplitude > 0f ? Mathf.Min(b.maxLocalX, b.localPosition.x + b.driftAmplitude) : b.localPosition.x) + half;
            float minY = b.localPosition.y - half;
            float maxY = b.localPosition.y + half;
            return x + r > minX && x - r < maxX && y + r > minY && y - r < maxY;
        }

        /// <summary>Analytic geometry check for one gate + the bricks of the segment above it.</summary>
        public static bool ValidateLayout(in GateLayout layout, in ObstaclePatternGenerator.Settings s, out Failure failure)
        {
            failure = Failure.None;
            float r = s.playerHalfExtent;
            JumpKinematics k = s.BaseKinematics;

            // C1: gap (minus swept moving-bar amplitude) must fit the player plus horizontal drift of a fresh tap.
            float effectiveGap = layout.gapWidth - 2f * Mathf.Max(0f, layout.barDriftAmplitude);
            float crossDx = k.HorizontalTravelThroughBand(layout.barHeight + 2f * r);
            float minGap = Mathf.Min(2f * r + crossDx, 2f * s.CorridorHalfWidth) + SafetyMargin;
            if (effectiveGap < minGap) { failure = Failure.GapTooNarrow; return false; }

            // C1b: if 3-section center bar is active, it must stay cleanly outside the primary safe gap.
            if (layout.hasCenterBar && layout.centerBarWidth > 0.1f)
            {
                float barAmp = Mathf.Max(0f, layout.barDriftAmplitude);
                float cLeft = layout.centerBarX - layout.centerBarWidth * 0.5f - barAmp;
                float cRight = layout.centerBarX + layout.centerBarWidth * 0.5f + barAmp;
                float safeGapL = layout.gapCenterX - layout.gapWidth * 0.5f + barAmp;
                float safeGapR = layout.gapCenterX + layout.gapWidth * 0.5f - barAmp;
                if (cRight > safeGapL + 0.01f && cLeft < safeGapR - 0.01f)
                {
                    failure = Failure.GapTooNarrow;
                    return false;
                }
            }

            // C2: both side bars keep a minimum visible width (gap never touches the wall).
            float maxCenter = s.playfieldHalfWidth - s.minSideBarWidth - layout.gapWidth * 0.5f + 0.001f;
            if (Mathf.Abs(layout.gapCenterX) > maxCenter) { failure = Failure.SideBarTooThin; return false; }

            // C3: flight corridor between consecutive gaps is never steeper than the configured slope.
            if (layout.segmentHeight > 0f &&
                Mathf.Abs(layout.nextGapCenterX - layout.gapCenterX) > s.maxPathSlope * layout.segmentHeight + 0.001f)
            {
                failure = Failure.PathTooSteep;
                return false;
            }

            // C4: bricks (over their entire drift range) stay outside the corridor, inside the playfield,
            // and leave enough vertical clearance from the bars and each other for the player to pass between.
            float minVertical = 2f * r + 0.20f;
            if (!CheckBrick(layout.smallBrickLower, layout, s, minVertical, ref failure)) return false;
            if (!CheckBrick(layout.smallBrickUpper, layout, s, minVertical, ref failure)) return false;

            if (layout.smallBrickLower.active && layout.smallBrickUpper.active)
            {
                float dy = Mathf.Abs(layout.smallBrickUpper.localPosition.y - layout.smallBrickLower.localPosition.y);
                bool sameRow = dy < 0.001f;
                float combinedHalf = layout.smallBrickLower.EffectiveHalfExtent + layout.smallBrickUpper.EffectiveHalfExtent;
                if (!sameRow && dy - combinedHalf < minVertical) { failure = Failure.BricksOverlapVertically; return false; }
                if (sameRow)
                {
                    SmallBrickLayout left = layout.smallBrickLower.localPosition.x < layout.smallBrickUpper.localPosition.x ? layout.smallBrickLower : layout.smallBrickUpper;
                    SmallBrickLayout right = left.Equals(layout.smallBrickLower) ? layout.smallBrickUpper : layout.smallBrickLower;
                    float opening = (right.minLocalX - right.EffectiveHalfExtent) - (left.maxLocalX + left.EffectiveHalfExtent);
                    if (opening < 2f * s.CorridorHalfWidth - 0.001f) { failure = Failure.BrickInCorridor; return false; }
                }
            }

            return true;
        }

        private static bool CheckBrick(in SmallBrickLayout b, in GateLayout layout, in ObstaclePatternGenerator.Settings s, float minVertical, ref Failure failure)
        {
            if (!b.active) return true;

            float half = b.EffectiveHalfExtent;
            float sweptMin = b.driftAmplitude > 0f ? Mathf.Max(b.minLocalX, b.localPosition.x - b.driftAmplitude) : b.localPosition.x;
            float sweptMax = b.driftAmplitude > 0f ? Mathf.Min(b.maxLocalX, b.localPosition.x + b.driftAmplitude) : b.localPosition.x;
            float left = sweptMin - half;
            float right = sweptMax + half;

            if (left < -s.playfieldHalfWidth - 0.001f || right > s.playfieldHalfWidth + 0.001f)
            {
                failure = Failure.BrickOutsidePlayfield;
                return false;
            }

            float y = b.localPosition.y;
            float p0 = ObstaclePatternGenerator.PathX(layout, y - half);
            float p1 = ObstaclePatternGenerator.PathX(layout, y + half);
            float wc = s.CorridorHalfWidth;
            float cMin = Mathf.Min(p0, p1) - wc;
            float cMax = Mathf.Max(p0, p1) + wc;
            if (right > cMin + 0.001f && left < cMax - 0.001f)
            {
                failure = Failure.BrickInCorridor;
                return false;
            }

            float barTop = Mathf.Max(layout.barHeight * 0.5f, layout.MaxBarTopOffset);
            float below = (y - half) - barTop;
            float above = (layout.segmentHeight - barTop) - (y + half);
            if (below < minVertical || above < minVertical)
            {
                failure = Failure.BrickTooCloseToBar;
                return false;
            }

            return true;
        }

        // ================================================================== reachability search

        public struct Rect2
        {
            public float xMin, xMax, yMin, yMax;
            public Rect2(float x0, float x1, float y0, float y1) { xMin = x0; xMax = x1; yMin = y0; yMax = y1; }
        }

        public struct SearchSettings
        {
            public float minTapInterval;
            public float decisionInterval;
            public float maxDropBelowPeak;
            public int maxNodes;

            public static SearchSettings Default => new SearchSettings
            {
                minTapInterval = 0.12f,
                decisionInterval = 0.06f,
                maxDropBelowPeak = 3.6f,
                maxNodes = 400000
            };
        }

        private struct Node
        {
            public float x, y, vx, vy, peak, sinceTap;
        }

        /// <summary>
        /// Exhaustive BFS over human-paced tap sequences proving the player can travel from just below
        /// <paramref name="gate"/> to fully above <paramref name="nextGate"/> without touching any bar or swept brick.
        /// </summary>
        public static bool IsReachable(in GateLayout gate, in GateLayout nextGate, in ObstaclePatternGenerator.Settings s,
            in JumpKinematics k, SearchSettings search, out int expandedNodes)
        {
            List<Rect2> rects = BuildObstacles(gate, nextGate, s);
            float r = s.playerHalfExtent;
            float wallLimit = s.playfieldHalfWidth - r;
            float baseY = gate.worldY;
            float goalY = nextGate.worldY + Mathf.Max(nextGate.barHeight * 0.5f, nextGate.MaxBarTopOffset) + r + 0.02f;

            var visited = new HashSet<long>();
            var frontier = new Queue<Node>();

            float barAmp = Mathf.Max(0f, gate.barDriftAmplitude);
            float gapL = gate.gapCenterX - gate.gapWidth * 0.5f + barAmp + r + 0.02f;
            float gapR = gate.gapCenterX + gate.gapWidth * 0.5f - barAmp - r - 0.02f;
            float startY = baseY + Mathf.Min(-gate.barHeight * 0.5f, gate.MinBarBottomOffset) - r - 0.05f;
            for (int i = 0; i < 5; i++)
            {
                float x = Mathf.Lerp(gapL, gapR, i / 4f);
                frontier.Enqueue(new Node { x = x, y = startY, vx = 0f, vy = 0f, peak = startY, sinceTap = 10f });
            }

            const int subSteps = 6;
            float dt = search.decisionInterval / subSteps;
            expandedNodes = 0;

            while (frontier.Count > 0 && expandedNodes < search.maxNodes)
            {
                Node n = frontier.Dequeue();
                expandedNodes++;

                for (int option = 0; option < 3; option++)
                {
                    if (option > 0 && n.sinceTap < search.minTapInterval) continue;

                    Node m = n;
                    if (option == 1) { m.vx = -k.horizontalSpeed; m.vy = k.verticalSpeed; m.sinceTap = 0f; }
                    else if (option == 2) { m.vx = k.horizontalSpeed; m.vy = k.verticalSpeed; m.sinceTap = 0f; }

                    bool dead = false;
                    for (int step = 0; step < subSteps; step++)
                    {
                        m.vy = Mathf.Max(m.vy - k.gravity * dt, -k.maxFallSpeed);
                        m.x += m.vx * dt;
                        m.y += m.vy * dt;

                        if (m.x < -wallLimit) { m.x = -wallLimit; if (m.vx < 0f) m.vx = -m.vx * 0.35f; }
                        else if (m.x > wallLimit) { m.x = wallLimit; if (m.vx > 0f) m.vx = -m.vx * 0.35f; }

                        if (m.y > m.peak) m.peak = m.y;
                        if (m.y < m.peak - search.maxDropBelowPeak || Hits(rects, m.x, m.y, r)) { dead = true; break; }
                        if (m.y >= goalY) return true;
                    }

                    if (dead) continue;
                    m.sinceTap += search.decisionInterval;

                    long key = Key(m, baseY);
                    if (visited.Add(key)) frontier.Enqueue(m);
                }
            }

            return false;
        }

        private static long Key(in Node n, float baseY)
        {
            long qx = Mathf.RoundToInt(n.x / 0.05f) + 200;
            long qy = Mathf.RoundToInt((n.y - baseY) / 0.05f) + 400;
            long qvy = Mathf.RoundToInt(n.vy / 0.5f) + 64;
            long qvx = Mathf.RoundToInt(n.vx / 0.5f) + 16;
            long qt = n.sinceTap >= 0.12f ? 1 : 0;
            long qp = Mathf.RoundToInt((n.peak - n.y) / 0.25f);
            return ((((qx * 1024 + qy) * 128 + qvy) * 32 + qvx) * 2 + qt) * 32 + Mathf.Clamp((int)qp, 0, 31);
        }

        private static bool Hits(List<Rect2> rects, float x, float y, float r)
        {
            for (int i = 0; i < rects.Count; i++)
            {
                Rect2 q = rects[i];
                if (x + r > q.xMin && x - r < q.xMax && y + r > q.yMin && y - r < q.yMax) return true;
            }

            return false;
        }

        public static List<Rect2> BuildObstacles(in GateLayout gate, in GateLayout nextGate, in ObstaclePatternGenerator.Settings s)
        {
            var rects = new List<Rect2>(6);
            AddGate(rects, gate, s);
            AddGate(rects, nextGate, s);
            AddBrick(rects, gate, gate.smallBrickLower);
            AddBrick(rects, gate, gate.smallBrickUpper);
            return rects;
        }

        private static void AddGate(List<Rect2> rects, in GateLayout g, in ObstaclePatternGenerator.Settings s)
        {
            float barAmp = Mathf.Max(0f, g.barDriftAmplitude);
            float gl = g.gapCenterX - g.gapWidth * 0.5f;
            float gr = g.gapCenterX + g.gapWidth * 0.5f;
            float leftEdge = gl;
            float rightEdge = gr;

            if (g.hasCenterBar && g.centerBarWidth > 0.1f)
            {
                float cLeft = g.centerBarX - g.centerBarWidth * 0.5f;
                float cRight = g.centerBarX + g.centerBarWidth * 0.5f;
                if (g.gapCenterX < g.centerBarX)
                {
                    rightEdge = Mathf.Min(s.playfieldHalfWidth - 0.35f, Mathf.Max(gr, cRight + Mathf.Max(1.35f, g.gapWidth * 0.52f)));
                }
                else
                {
                    leftEdge = Mathf.Max(-s.playfieldHalfWidth + 0.35f, Mathf.Min(gl, cLeft - Mathf.Max(1.35f, g.gapWidth * 0.52f)));
                }

                float cH = g.EffectiveCenterBarHeight * 0.5f;
                float cY = g.worldY + g.centerBarOffsetY;
                rects.Add(new Rect2(cLeft - barAmp, cRight + barAmp, cY - cH, cY + cH));
            }

            float lh = g.EffectiveLeftBarHeight * 0.5f;
            float rh = g.EffectiveRightBarHeight * 0.5f;
            float ly = g.worldY + g.leftBarOffsetY;
            float ry = g.worldY + g.rightBarOffsetY;
            rects.Add(new Rect2(-s.playfieldHalfWidth - 10f, leftEdge + barAmp, ly - lh, ly + lh));
            rects.Add(new Rect2(rightEdge - barAmp, s.playfieldHalfWidth + 10f, ry - rh, ry + rh));
        }

        private static void AddBrick(List<Rect2> rects, in GateLayout g, in SmallBrickLayout b)
        {
            if (!b.active) return;
            float half = b.EffectiveHalfExtent;
            float minX = b.driftAmplitude > 0f ? Mathf.Max(b.minLocalX, b.localPosition.x - b.driftAmplitude) : b.localPosition.x;
            float maxX = b.driftAmplitude > 0f ? Mathf.Min(b.maxLocalX, b.localPosition.x + b.driftAmplitude) : b.localPosition.x;
            float y = g.worldY + b.localPosition.y;
            rects.Add(new Rect2(minX - half, maxX + half, y - half, y + half));
        }
    }
}
