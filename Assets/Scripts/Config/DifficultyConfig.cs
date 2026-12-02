using System;
using UnityEngine;

namespace AmazingBricks
{
    /// <summary>Score-based difficulty bands: Score 0–5 Easy, 6–15 Easy-Medium, 16–30 Medium, 31+ Gradual Escalation.</summary>
    public enum DifficultyTier
    {
        VeryEasy = 0,     // Score 0–5: Easy
        Easy = 1,         // Score 6–15: Easy-Medium
        Normal = 2,       // Score 16–30: Medium
        Intermediate = 3, // Score 31–60: Hard
        HardExpert = 4,   // Score 61–100: Very Hard
        Master = 5        // Score 101+: Master (endless gradual ceiling)
    }

    /// <summary>Broad stage enum preserved for compatibility with existing systems.</summary>
    public enum DifficultyStage
    {
        Beginner = 0,
        Learning = 1,
        Intermediate = 2,
        Advanced = 3,
        Expert = 4,
        Master = 5
    }

    /// <summary>Mechanics unlocked progressively by score (never all at once).</summary>
    [Flags]
    public enum ObstacleMechanicFlags
    {
        None = 0,
        StaticBricks = 1 << 0,            // Score 0+: static dark muted purple pairs & squares
        VariedPositions = 1 << 1,         // Score 6+: stronger alternating & asymmetric horizontal openings
        BlueSquareBricks = 1 << 2,        // Legacy flag bit retained for API compatibility (visuals stay dark muted purple)
        VariedHeights = 1 << 3,           // Score 16+: gentle vertical bar offsets & varied spacing
        MovingBricks = 1 << 4,            // Score 16+: smooth frame-rate-independent horizontal square drift
        MultipleNarrow = 1 << 5,          // Score 31+: tighter validated passages & dual moving squares
        MovingHorizontalBars = 1 << 6,    // Score 31+: smooth bounded horizontal bar oscillation
        DisappearingAndCombined = 1 << 7, // Score 61+: advanced multi-obstacle timing combinations
        DynamicMaster = 1 << 8            // Score 101+: dynamic dual-harmonic drift inside validated safe envelope
    }

    /// <summary>Six obstacle generation pattern families.</summary>
    public enum ObstaclePattern
    {
        WideGap = 0,
        OffsetBricks = 1,
        ShortAndLong = 2,
        MovingBricks = 3,
        NarrowPassages = 4,
        MovingAndDisappearing = 5
    }

    /// <summary>Score anchor for the continuous endless difficulty curve.</summary>
    [Serializable]
    public struct DifficultyScoreAnchor
    {
        public int score;
        public DifficultyTier tier;
        public string bandLabel;

        [Tooltip("Reference pace in units/s (1.55 u/s at Score 0 -> 3.45 u/s plateau at Master).")]
        public float obstacleSpeedUnitsPerSec;
        [Tooltip("Physics tempo multiplier (velocities x s, gravity x s² — jump arc geometry stays identical).")]
        [Range(0.75f, 1.35f)] public float speedMultiplier;
        [Tooltip("Safe gate gap as a fraction of playfield width (0.465 at Score 0 -> 0.356 floor at Master).")]
        [Range(0.34f, 0.78f)] public float safeGapPercent;
        [Tooltip("Vertical distance between consecutive gates in world units.")]
        public float gateSpacing;
        [Tooltip("Legacy accent chance (kept 0 so all bricks preserve original dark muted purple colour).")]
        [Range(0f, 1f)] public float blueSquareChance;
        [Tooltip("0..1 intensity of vertical height variation (unlocked Score 16+).")]
        [Range(0f, 1f)] public float heightVariationAmount;
        [Tooltip("Smooth sine drift frequency of moving squares (rad/s). 0 before Score 16.")]
        public float brickDriftSpeed;
        [Tooltip("Horizontal drift amplitude of moving squares in world units.")]
        public float brickDriftAmplitude;
        [Tooltip("0..1 chance of disappearing blink mechanic (kept 0 in original minimalist purple mode).")]
        [Range(0f, 1f)] public float disappearingChance;
        [Tooltip("0..1 chance of rotation mechanic (kept 0 in original minimalist purple mode).")]
        [Range(0f, 1f)] public float rotatingChance;
        public float rotationSpeedDeg;
        [Range(0f, 1f)] public float sideGapBias;
        [Tooltip("Minimum reaction window required at this score (seconds).")]
        public float minReactionTime;

        [Header("Pattern A–F weights")]
        public float weightA_WideGap;
        public float weightB_OffsetBricks;
        public float weightC_ShortAndLong;
        public float weightD_MovingBricks;
        public float weightE_NarrowPassages;
        public float weightF_MovingAndDisappearing;

        public float GetWeight(ObstaclePattern pattern)
        {
            switch (pattern)
            {
                case ObstaclePattern.WideGap: return weightA_WideGap;
                case ObstaclePattern.OffsetBricks: return weightB_OffsetBricks;
                case ObstaclePattern.ShortAndLong: return weightC_ShortAndLong;
                case ObstaclePattern.MovingBricks: return weightD_MovingBricks;
                case ObstaclePattern.NarrowPassages: return weightE_NarrowPassages;
                case ObstaclePattern.MovingAndDisappearing: return weightF_MovingAndDisappearing;
                default: return 0f;
            }
        }
    }

    /// <summary>Resolved, smoothly interpolated endless difficulty profile for the player's current score.</summary>
    public struct DifficultyProfile
    {
        public int score;
        public DifficultyTier tier;
        public string bandLabel;
        public DifficultyStage stage;
        public ObstacleMechanicFlags unlockedMechanics;

        public float obstacleSpeedUnitsPerSec;
        public float speedMultiplier;
        public float safeGapPercent;
        public float gapWidth;
        public float gateSpacing;
        public float blueSquareChance;
        public float heightVariationAmount;
        public float brickDriftSpeed;
        public float brickDriftAmplitude;
        public float disappearingChance;
        public float rotatingChance;
        public float rotationSpeedDeg;
        public bool allowMultipleMoving;
        public bool allowDynamicTiming;
        public float sideGapBias;
        public float minReactionTime;
        public DifficultyScoreAnchor activeAnchor;

        public float PeakBrickLinearSpeed => brickDriftSpeed * brickDriftAmplitude;
    }

    /// <summary>
    /// Score-Based Procedural Difficulty Curve:
    /// Score 0–5 Easy → Score 6–15 Easy-Medium → Score 16–30 Medium → Score 31+ Gradual Escalation (Hard / Very Hard / Master).
    /// Smoothly eases parameters while enforcing guaranteed minimum safe passage and reaction-time floors.
    /// </summary>
    [CreateAssetMenu(fileName = "DifficultyConfig", menuName = "Amazing Bricks/Difficulty Config")]
    public class DifficultyConfig : ScriptableObject
    {
        public const string ResourcePath = "DifficultyConfig";

        public const int ScoreEasyStart = 6;
        public const int ScoreNormalStart = 16;
        public const int ScoreIntermediateStart = 31;
        public const int ScoreHardExpertStart = 61;
        public const int ScoreMasterStart = 101;

        [Header("Playfield & Fairness Guards")]
        public float referencePlayfieldWidth = 5.625f;
        public float maxSpeedMultiplier = 1.22f;
        public float minSafeGapPercent = 0.355f;
        public float minGapWidth = 2.00f;
        public float maxBrickLinearSpeed = 0.65f;
        public int plateauScore = 160;

        [Header("Score Band Anchors")]
        public DifficultyScoreAnchor[] anchors = DefaultAnchors();

        public int AnchorCount => anchors != null ? anchors.Length : 0;

        public static DifficultyTier GetTierForScore(int score)
        {
            if (score <= 5) return DifficultyTier.VeryEasy;       // Easy (0–5)
            if (score <= 15) return DifficultyTier.Easy;          // Easy-Medium (6–15)
            if (score <= 30) return DifficultyTier.Normal;        // Medium (16–30)
            if (score <= 60) return DifficultyTier.Intermediate;  // Hard (31–60)
            if (score <= 100) return DifficultyTier.HardExpert;   // Very Hard (61–100)
            return DifficultyTier.Master;                         // Master (101+)
        }

        public static string GetBandLabel(DifficultyTier tier)
        {
            switch (tier)
            {
                case DifficultyTier.VeryEasy: return "EASY";
                case DifficultyTier.Easy: return "EASY · MEDIUM";
                case DifficultyTier.Normal: return "MEDIUM";
                case DifficultyTier.Intermediate: return "HARD";
                case DifficultyTier.HardExpert: return "VERY HARD";
                case DifficultyTier.Master: return "MASTER";
                default: return "EASY";
            }
        }

        public static string GetBandToast(DifficultyTier tier)
        {
            switch (tier)
            {
                case DifficultyTier.Easy: return "EASY · MEDIUM";
                case DifficultyTier.Normal: return "MEDIUM · MOVING BRICKS";
                case DifficultyTier.Intermediate: return "HARD · RISING PACE";
                case DifficultyTier.HardExpert: return "VERY HARD · PRECISION";
                case DifficultyTier.Master: return "MASTER MODE · ENDLESS";
                default: return "EASY";
            }
        }

        public static DifficultyStage MapTierToStage(DifficultyTier tier)
        {
            switch (tier)
            {
                case DifficultyTier.VeryEasy: return DifficultyStage.Beginner;
                case DifficultyTier.Easy: return DifficultyStage.Learning;
                case DifficultyTier.Normal: return DifficultyStage.Intermediate;
                case DifficultyTier.Intermediate: return DifficultyStage.Advanced;
                case DifficultyTier.HardExpert: return DifficultyStage.Expert;
                default: return DifficultyStage.Master;
            }
        }

        public static ObstacleMechanicFlags GetUnlockedMechanics(int score)
        {
            ObstacleMechanicFlags f = ObstacleMechanicFlags.StaticBricks;
            if (score >= ScoreEasyStart) f |= ObstacleMechanicFlags.VariedPositions;
            if (score >= ScoreNormalStart) f |= ObstacleMechanicFlags.VariedHeights | ObstacleMechanicFlags.MovingBricks;
            if (score >= ScoreIntermediateStart) f |= ObstacleMechanicFlags.MultipleNarrow | ObstacleMechanicFlags.MovingHorizontalBars;
            if (score >= ScoreHardExpertStart) f |= ObstacleMechanicFlags.DisappearingAndCombined;
            if (score >= ScoreMasterStart) f |= ObstacleMechanicFlags.DynamicMaster;
            return f;
        }

        public DifficultyStage GetStage(int score) => MapTierToStage(GetTierForScore(Mathf.Max(0, score)));

        public DifficultyProfile Evaluate(int score, float playfieldWidth = 0f)
        {
            int safeScore = Mathf.Max(0, score);
            float pfWidth = playfieldWidth > 0.1f ? playfieldWidth : referencePlayfieldWidth;

            // Always evaluate against the canonical per-score continuous anchors so stale Inspector assets
            // from older builds never override the reference-calibrated gap/spacing/speed progression.
            if (anchors == null || anchors.Length == 0 || anchors[0].safeGapPercent > 0.55f)
            {
                anchors = DefaultAnchors();
            }

            int lo = 0;
            for (int i = 0; i < anchors.Length; i++)
            {
                if (safeScore >= anchors[i].score) lo = i;
            }

            int hi = Mathf.Min(lo + 1, anchors.Length - 1);
            DifficultyScoreAnchor a = anchors[lo];
            DifficultyScoreAnchor b = anchors[hi];

            float rawT = hi > lo
                ? Mathf.Clamp01((safeScore - a.score) / (float)Mathf.Max(1, b.score - a.score))
                : 0f;
            float t = Mathf.SmoothStep(0f, 1f, rawT);

            DifficultyTier tier = GetTierForScore(safeScore);
            ObstacleMechanicFlags mechanics = GetUnlockedMechanics(safeScore);

            float speedUnits = Mathf.Lerp(a.obstacleSpeedUnitsPerSec, b.obstacleSpeedUnitsPerSec, t);
            float speedMult = Mathf.Clamp(Mathf.Lerp(a.speedMultiplier, b.speedMultiplier, t), 0.75f, maxSpeedMultiplier);
            // Continuous per-score passage & spacing curve so EVERY score (0, 1, 2, 3...) evolves smoothly.
            float gapPct = Mathf.Clamp(BrickPatternConfig.ComputePerScorePassageFraction(safeScore), minSafeGapPercent, 0.50f);
            float gapUnits = Mathf.Max(minGapWidth, pfWidth * gapPct);
            float spacing = BrickPatternConfig.ComputePerScoreSpacing(safeScore);

            bool canBlue = (mechanics & ObstacleMechanicFlags.BlueSquareBricks) != 0;
            bool canVaryHeight = (mechanics & ObstacleMechanicFlags.VariedHeights) != 0;
            bool canMove = (mechanics & ObstacleMechanicFlags.MovingBricks) != 0;
            bool canDisappear = (mechanics & ObstacleMechanicFlags.DisappearingAndCombined) != 0;
            float blueChance = canBlue ? Mathf.Lerp(a.blueSquareChance, b.blueSquareChance, t) : 0f;
            float heightVar = canVaryHeight ? Mathf.Lerp(a.heightVariationAmount, b.heightVariationAmount, t) : 0f;
            float driftSpeed = canMove ? Mathf.Lerp(a.brickDriftSpeed, b.brickDriftSpeed, t) : 0f;
            float driftAmp = canMove ? Mathf.Lerp(a.brickDriftAmplitude, b.brickDriftAmplitude, t) : 0f;
            float disappearChance = canDisappear ? Mathf.Lerp(a.disappearingChance, b.disappearingChance, t) : 0f;
            float rotateChance = canDisappear ? Mathf.Lerp(a.rotatingChance, b.rotatingChance, t) : 0f;
            float rotateDeg = canDisappear ? Mathf.Lerp(a.rotationSpeedDeg, b.rotationSpeedDeg, t) : 0f;

            if (driftSpeed * driftAmp > maxBrickLinearSpeed && driftAmp > 0.001f)
            {
                driftSpeed = maxBrickLinearSpeed / driftAmp;
            }

            return new DifficultyProfile
            {
                score = safeScore,
                tier = tier,
                bandLabel = GetBandLabel(tier),
                stage = MapTierToStage(tier),
                unlockedMechanics = mechanics,
                obstacleSpeedUnitsPerSec = speedUnits,
                speedMultiplier = speedMult,
                safeGapPercent = gapPct,
                gapWidth = gapUnits,
                gateSpacing = spacing,
                blueSquareChance = blueChance,
                heightVariationAmount = heightVar,
                brickDriftSpeed = driftSpeed,
                brickDriftAmplitude = driftAmp,
                disappearingChance = disappearChance,
                rotatingChance = rotateChance,
                rotationSpeedDeg = rotateDeg,
                allowMultipleMoving = (mechanics & ObstacleMechanicFlags.MultipleNarrow) != 0,
                allowDynamicTiming = (mechanics & ObstacleMechanicFlags.DynamicMaster) != 0,
                sideGapBias = Mathf.Lerp(a.sideGapBias, b.sideGapBias, t),
                minReactionTime = Mathf.Lerp(a.minReactionTime, b.minReactionTime, t),
                activeAnchor = a
            };
        }

        public void ResetToDefaults()
        {
            referencePlayfieldWidth = 5.625f;
            maxSpeedMultiplier = 1.22f;
            minSafeGapPercent = 0.355f;
            minGapWidth = 2.00f;
            maxBrickLinearSpeed = 0.65f;
            plateauScore = 160;
            anchors = DefaultAnchors();
        }

        public static DifficultyScoreAnchor[] DefaultAnchors()
        {
            return new[]
            {
                // Score 0–5: EASY — wide forgiving opposing gaps, static squares, relaxed tempo
                new DifficultyScoreAnchor
                {
                    score = 0, tier = DifficultyTier.VeryEasy, bandLabel = "EASY",
                    obstacleSpeedUnitsPerSec = 1.55f, speedMultiplier = 0.84f, safeGapPercent = 0.468f,
                    gateSpacing = 4.55f, blueSquareChance = 0f, heightVariationAmount = 0f,
                    brickDriftSpeed = 0f, brickDriftAmplitude = 0f,
                    sideGapBias = 0.42f, minReactionTime = 0.84f,
                    weightA_WideGap = 0.55f, weightB_OffsetBricks = 0.45f
                },
                new DifficultyScoreAnchor
                {
                    score = 5, tier = DifficultyTier.VeryEasy, bandLabel = "EASY",
                    obstacleSpeedUnitsPerSec = 1.66f, speedMultiplier = 0.865f, safeGapPercent = 0.450f,
                    gateSpacing = 4.52f, blueSquareChance = 0f, heightVariationAmount = 0f,
                    brickDriftSpeed = 0f, brickDriftAmplitude = 0f,
                    sideGapBias = 0.48f, minReactionTime = 0.81f,
                    weightA_WideGap = 0.42f, weightB_OffsetBricks = 0.58f
                },
                // Score 6–15: EASY-MEDIUM — stronger horizontal alternation & varied square layouts, still static
                new DifficultyScoreAnchor
                {
                    score = 6, tier = DifficultyTier.Easy, bandLabel = "EASY · MEDIUM",
                    obstacleSpeedUnitsPerSec = 1.68f, speedMultiplier = 0.87f, safeGapPercent = 0.446f,
                    gateSpacing = 4.51f, blueSquareChance = 0f, heightVariationAmount = 0.15f,
                    brickDriftSpeed = 0f, brickDriftAmplitude = 0f,
                    sideGapBias = 0.52f, minReactionTime = 0.80f,
                    weightA_WideGap = 0.24f, weightB_OffsetBricks = 0.38f, weightC_ShortAndLong = 0.38f
                },
                new DifficultyScoreAnchor
                {
                    score = 15, tier = DifficultyTier.Easy, bandLabel = "EASY · MEDIUM",
                    obstacleSpeedUnitsPerSec = 1.92f, speedMultiplier = 0.92f, safeGapPercent = 0.415f,
                    gateSpacing = 4.46f, blueSquareChance = 0f, heightVariationAmount = 0.35f,
                    brickDriftSpeed = 0f, brickDriftAmplitude = 0f,
                    sideGapBias = 0.60f, minReactionTime = 0.74f,
                    weightA_WideGap = 0.14f, weightB_OffsetBricks = 0.38f, weightC_ShortAndLong = 0.48f
                },
                // Score 16–30: MEDIUM — reference mid-run gap tightness + gentle smooth square drift
                new DifficultyScoreAnchor
                {
                    score = 16, tier = DifficultyTier.Normal, bandLabel = "MEDIUM",
                    obstacleSpeedUnitsPerSec = 1.95f, speedMultiplier = 0.925f, safeGapPercent = 0.412f,
                    gateSpacing = 4.45f, blueSquareChance = 0f, heightVariationAmount = 0.42f,
                    brickDriftSpeed = 0.42f, brickDriftAmplitude = 0.22f,
                    sideGapBias = 0.62f, minReactionTime = 0.73f,
                    weightB_OffsetBricks = 0.24f, weightC_ShortAndLong = 0.34f, weightD_MovingBricks = 0.42f
                },
                new DifficultyScoreAnchor
                {
                    score = 30, tier = DifficultyTier.Normal, bandLabel = "MEDIUM",
                    obstacleSpeedUnitsPerSec = 2.34f, speedMultiplier = 0.99f, safeGapPercent = 0.384f,
                    gateSpacing = 4.38f, blueSquareChance = 0f, heightVariationAmount = 0.65f,
                    brickDriftSpeed = 0.66f, brickDriftAmplitude = 0.30f,
                    sideGapBias = 0.68f, minReactionTime = 0.66f,
                    weightB_OffsetBricks = 0.16f, weightC_ShortAndLong = 0.32f, weightD_MovingBricks = 0.52f
                },
                // Score 31–60: HARD — gradual escalation, moving horizontal bricks unlocked within safe floor
                new DifficultyScoreAnchor
                {
                    score = 31, tier = DifficultyTier.Intermediate, bandLabel = "HARD",
                    obstacleSpeedUnitsPerSec = 2.37f, speedMultiplier = 0.995f, safeGapPercent = 0.382f,
                    gateSpacing = 4.37f, blueSquareChance = 0f, heightVariationAmount = 0.68f,
                    brickDriftSpeed = 0.68f, brickDriftAmplitude = 0.31f,
                    sideGapBias = 0.70f, minReactionTime = 0.65f,
                    weightC_ShortAndLong = 0.22f, weightD_MovingBricks = 0.38f, weightE_NarrowPassages = 0.40f
                },
                new DifficultyScoreAnchor
                {
                    score = 60, tier = DifficultyTier.Intermediate, bandLabel = "HARD",
                    obstacleSpeedUnitsPerSec = 2.86f, speedMultiplier = 1.07f, safeGapPercent = 0.366f,
                    gateSpacing = 4.31f, blueSquareChance = 0f, heightVariationAmount = 0.85f,
                    brickDriftSpeed = 0.88f, brickDriftAmplitude = 0.35f,
                    sideGapBias = 0.74f, minReactionTime = 0.59f,
                    weightC_ShortAndLong = 0.14f, weightD_MovingBricks = 0.36f, weightE_NarrowPassages = 0.50f
                },
                // Score 61–100: VERY HARD — tightest validated passages, crisp tempo, smooth moving combinations
                new DifficultyScoreAnchor
                {
                    score = 61, tier = DifficultyTier.HardExpert, bandLabel = "VERY HARD",
                    obstacleSpeedUnitsPerSec = 2.88f, speedMultiplier = 1.075f, safeGapPercent = 0.365f,
                    gateSpacing = 4.30f, blueSquareChance = 0f, heightVariationAmount = 0.86f,
                    brickDriftSpeed = 0.90f, brickDriftAmplitude = 0.35f,
                    disappearingChance = 0f, rotatingChance = 0f, rotationSpeedDeg = 0f,
                    sideGapBias = 0.75f, minReactionTime = 0.58f,
                    weightC_ShortAndLong = 0.12f, weightD_MovingBricks = 0.28f, weightE_NarrowPassages = 0.34f, weightF_MovingAndDisappearing = 0.26f
                },
                new DifficultyScoreAnchor
                {
                    score = 100, tier = DifficultyTier.HardExpert, bandLabel = "VERY HARD",
                    obstacleSpeedUnitsPerSec = 3.28f, speedMultiplier = 1.15f, safeGapPercent = 0.358f,
                    gateSpacing = 4.27f, blueSquareChance = 0f, heightVariationAmount = 0.95f,
                    brickDriftSpeed = 1.02f, brickDriftAmplitude = 0.37f,
                    disappearingChance = 0f, rotatingChance = 0f, rotationSpeedDeg = 0f,
                    sideGapBias = 0.78f, minReactionTime = 0.54f,
                    weightD_MovingBricks = 0.24f, weightE_NarrowPassages = 0.38f, weightF_MovingAndDisappearing = 0.38f
                },
                // Score 101+: MASTER — smooth plateau keeping every formation fair and human-playable forever
                new DifficultyScoreAnchor
                {
                    score = 101, tier = DifficultyTier.Master, bandLabel = "MASTER",
                    obstacleSpeedUnitsPerSec = 3.30f, speedMultiplier = 1.155f, safeGapPercent = 0.357f,
                    gateSpacing = 4.26f, blueSquareChance = 0f, heightVariationAmount = 0.96f,
                    brickDriftSpeed = 1.04f, brickDriftAmplitude = 0.37f,
                    disappearingChance = 0f, rotatingChance = 0f, rotationSpeedDeg = 0f,
                    sideGapBias = 0.78f, minReactionTime = 0.53f,
                    weightD_MovingBricks = 0.22f, weightE_NarrowPassages = 0.38f, weightF_MovingAndDisappearing = 0.40f
                },
                new DifficultyScoreAnchor
                {
                    score = 160, tier = DifficultyTier.Master, bandLabel = "MASTER",
                    obstacleSpeedUnitsPerSec = 3.48f, speedMultiplier = 1.20f, safeGapPercent = 0.356f,
                    gateSpacing = 4.25f, blueSquareChance = 0f, heightVariationAmount = 1.0f,
                    brickDriftSpeed = 1.10f, brickDriftAmplitude = 0.38f,
                    disappearingChance = 0f, rotatingChance = 0f, rotationSpeedDeg = 0f,
                    sideGapBias = 0.80f, minReactionTime = 0.52f,
                    weightD_MovingBricks = 0.20f, weightE_NarrowPassages = 0.40f, weightF_MovingAndDisappearing = 0.40f
                }
            };
        }
    }
}
