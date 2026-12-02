using System;
using UnityEngine;

namespace AmazingBricks
{
    /// <summary>Endless score-based difficulty bands (Score 0–10 Easy through Score 101+ Master).</summary>
    public enum DifficultyTier
    {
        VeryEasy = 0,     // Score 0–10: Easy (11 curated unique opening patterns, zero movement)
        Easy = 1,         // Score 11–20: Easy to Normal (10 curated patterns, blue squares, offsets, 3-section)
        Normal = 2,       // Score 21–40: Normal (moving small squares, varied heights & spacing, multiple obstacles)
        Intermediate = 3, // Score 41–60: Hard (moving horizontal bricks, narrower passages, multiple squares)
        HardExpert = 4,   // Score 61–100: Very Hard (moving+static combos, disappearing bricks, complex 3-section)
        Master = 5        // Score 101+: Master (continuous dynamic procedural combinations, endless)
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
        StaticBricks = 1 << 0,            // Score 0+: curated static arrangements (Score 0–10)
        VariedPositions = 1 << 1,         // Score 11+: offset horizontal bars, short/long, 3-section (Score 11–20)
        BlueSquareBricks = 1 << 2,        // Score 11+: small blue square obstacles
        VariedHeights = 1 << 3,           // Score 21+: different bar thicknesses, offsets & vertical spacing
        MovingBricks = 1 << 4,            // Score 21+: smooth small moving square obstacles
        MultipleNarrow = 1 << 5,          // Score 41+: narrower passages & multiple square obstacles
        MovingHorizontalBars = 1 << 6,    // Score 41+: moving horizontal gate bars
        DisappearingAndCombined = 1 << 7, // Score 61+: disappearing bricks & moving+static combinations
        DynamicMaster = 1 << 8            // Score 101+: dynamic dual-harmonic obstacle movement & endless mixes
    }

    /// <summary>
    /// Six dynamic brick generation pattern families (Pattern A through Pattern F).
    /// </summary>
    public enum ObstaclePattern
    {
        /// <summary>Pattern A: Two gate bars with a wide safe gap + single static brick tucked away (Very Easy).</summary>
        WideGap = 0,
        /// <summary>Pattern B: Offset brick arrangement (Easy).</summary>
        OffsetBricks = 1,
        /// <summary>Pattern C: Asymmetric short and long bars with staggered brick (Easy / Normal).</summary>
        ShortAndLong = 2,
        /// <summary>Pattern D: Moving bricks with smooth horizontal drift (Normal+).</summary>
        MovingBricks = 3,
        /// <summary>Pattern E: Multiple narrow passages / flanking corridor (Intermediate+).</summary>
        NarrowPassages = 4,
        /// <summary>Pattern F: Moving + disappearing (and rotating) obstacle combination (Hard/Expert+).</summary>
        MovingAndDisappearing = 5
    }

    /// <summary>Score anchor for the continuous endless difficulty curve.</summary>
    [Serializable]
    public struct DifficultyScoreAnchor
    {
        public int score;
        public DifficultyTier tier;
        public string bandLabel;

        [Tooltip("Reference pace in units/s (1.5 u/s at Score 0 -> 3.6 u/s plateau at Master).")]
        public float obstacleSpeedUnitsPerSec;
        [Tooltip("Physics tempo multiplier (velocities x s, gravity x s² — jump arc geometry stays identical).")]
        [Range(0.75f, 1.35f)] public float speedMultiplier;
        [Tooltip("Safe gate gap as a fraction of playfield width (0.70 at Score 0 -> 0.38 floor at Master).")]
        [Range(0.36f, 0.78f)] public float safeGapPercent;
        [Tooltip("Vertical distance between consecutive gates in world units.")]
        public float gateSpacing;
        [Tooltip("0..1 chance a small square obstacle uses the small blue square style (unlocked Score 10+).")]
        [Range(0f, 1f)] public float blueSquareChance;
        [Tooltip("0..1 intensity of gate-bar & brick height variation (unlocked Score 20+).")]
        [Range(0f, 1f)] public float heightVariationAmount;
        [Tooltip("Smooth sine drift frequency of moving bricks (rad/s). 0 before Score 20.")]
        public float brickDriftSpeed;
        [Tooltip("Horizontal drift amplitude of moving bricks in world units.")]
        public float brickDriftAmplitude;
        [Tooltip("0..1 chance of disappearing blink mechanic (unlocked Score 70+).")]
        [Range(0f, 1f)] public float disappearingChance;
        [Tooltip("0..1 chance of smooth brick rotation (unlocked Score 70+).")]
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
    /// Score-Based Procedural Obstacle Progression Curve:
    /// Score 0–10 Easy (11 unique opening patterns) → Score 11–20 Easy to Normal (10 unique patterns + blue squares) →
    /// Score 21–40 Normal (moving small squares, varied heights & spacing) → Score 41–60 Hard (moving horizontal bars,
    /// narrower passages, multiple squares) → Score 61–100 Very Hard (disappearing + moving/static combos) →
    /// Score 101+ Master (dynamic endless procedural generation).
    /// </summary>
    [CreateAssetMenu(fileName = "DifficultyConfig", menuName = "Amazing Bricks/Difficulty Config")]
    public class DifficultyConfig : ScriptableObject
    {
        public const string ResourcePath = "DifficultyConfig";

        public const int ScoreEasyStart = 11;
        public const int ScoreNormalStart = 21;
        public const int ScoreIntermediateStart = 41;
        public const int ScoreHardExpertStart = 61;
        public const int ScoreMasterStart = 101;

        [Header("Playfield & Fairness Guards")]
        public float referencePlayfieldWidth = 5.625f;
        public float maxSpeedMultiplier = 1.24f;
        public float minSafeGapPercent = 0.38f;
        public float minGapWidth = 2.0f;
        public float maxBrickLinearSpeed = 0.90f;
        public int plateauScore = 160;

        [Header("Score Band Anchors")]
        public DifficultyScoreAnchor[] anchors = DefaultAnchors();

        public int AnchorCount => anchors != null ? anchors.Length : 0;

        public static DifficultyTier GetTierForScore(int score)
        {
            if (score <= 10) return DifficultyTier.VeryEasy;
            if (score <= 20) return DifficultyTier.Easy;
            if (score <= 40) return DifficultyTier.Normal;
            if (score <= 60) return DifficultyTier.Intermediate;
            if (score <= 100) return DifficultyTier.HardExpert;
            return DifficultyTier.Master;
        }

        public static string GetBandLabel(DifficultyTier tier)
        {
            switch (tier)
            {
                case DifficultyTier.VeryEasy: return "EASY";
                case DifficultyTier.Easy: return "EASY · NORMAL";
                case DifficultyTier.Normal: return "NORMAL";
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
                case DifficultyTier.Easy: return "NEW PATTERNS · BLUE BRICKS";
                case DifficultyTier.Normal: return "NORMAL · MOVING BRICKS";
                case DifficultyTier.Intermediate: return "HARD · MOVING BARS";
                case DifficultyTier.HardExpert: return "VERY HARD · DISAPPEARING BRICKS";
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
            if (score >= ScoreEasyStart) f |= ObstacleMechanicFlags.VariedPositions | ObstacleMechanicFlags.BlueSquareBricks;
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

            if (anchors == null || anchors.Length == 0) anchors = DefaultAnchors();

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
            float gapPct = Mathf.Clamp(Mathf.Lerp(a.safeGapPercent, b.safeGapPercent, t), minSafeGapPercent, 0.76f);
            float gapUnits = Mathf.Max(minGapWidth, pfWidth * gapPct);
            float spacing = Mathf.Lerp(a.gateSpacing, b.gateSpacing, t);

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
            maxSpeedMultiplier = 1.24f;
            minSafeGapPercent = 0.38f;
            minGapWidth = 2.0f;
            maxBrickLinearSpeed = 0.90f;
            plateauScore = 160;
            anchors = DefaultAnchors();
        }

        public static DifficultyScoreAnchor[] DefaultAnchors()
        {
            return new[]
            {
                // Score 0–10: EASY — 11 unique opening patterns, wide safe gaps, slow tempo, zero moving obstacles
                new DifficultyScoreAnchor
                {
                    score = 0, tier = DifficultyTier.VeryEasy, bandLabel = "EASY",
                    obstacleSpeedUnitsPerSec = 1.50f, speedMultiplier = 0.81f, safeGapPercent = 0.68f,
                    gateSpacing = 5.10f, blueSquareChance = 0f, heightVariationAmount = 0f,
                    brickDriftSpeed = 0f, brickDriftAmplitude = 0f,
                    sideGapBias = 0.14f, minReactionTime = 0.88f,
                    weightA_WideGap = 0.55f, weightB_OffsetBricks = 0.45f
                },
                new DifficultyScoreAnchor
                {
                    score = 10, tier = DifficultyTier.VeryEasy, bandLabel = "EASY",
                    obstacleSpeedUnitsPerSec = 1.66f, speedMultiplier = 0.85f, safeGapPercent = 0.642f,
                    gateSpacing = 4.98f, blueSquareChance = 0f, heightVariationAmount = 0f,
                    brickDriftSpeed = 0f, brickDriftAmplitude = 0f,
                    sideGapBias = 0.22f, minReactionTime = 0.83f,
                    weightA_WideGap = 0.35f, weightB_OffsetBricks = 0.65f
                },
                // Score 11–20: EASY TO NORMAL — 10 unique patterns, small blue squares, offsets, 3-section gates (still static)
                new DifficultyScoreAnchor
                {
                    score = 11, tier = DifficultyTier.Easy, bandLabel = "EASY · NORMAL",
                    obstacleSpeedUnitsPerSec = 1.68f, speedMultiplier = 0.855f, safeGapPercent = 0.638f,
                    gateSpacing = 4.96f, blueSquareChance = 0.65f, heightVariationAmount = 0.35f,
                    brickDriftSpeed = 0f, brickDriftAmplitude = 0f,
                    sideGapBias = 0.28f, minReactionTime = 0.82f,
                    weightA_WideGap = 0.18f, weightB_OffsetBricks = 0.42f, weightC_ShortAndLong = 0.40f
                },
                new DifficultyScoreAnchor
                {
                    score = 20, tier = DifficultyTier.Easy, bandLabel = "EASY · NORMAL",
                    obstacleSpeedUnitsPerSec = 1.90f, speedMultiplier = 0.90f, safeGapPercent = 0.594f,
                    gateSpacing = 4.84f, blueSquareChance = 0.72f, heightVariationAmount = 0.55f,
                    brickDriftSpeed = 0f, brickDriftAmplitude = 0f,
                    sideGapBias = 0.40f, minReactionTime = 0.76f,
                    weightA_WideGap = 0.10f, weightB_OffsetBricks = 0.40f, weightC_ShortAndLong = 0.50f
                },
                // Score 21–40: NORMAL — moving small square obstacles, varied heights & spacing, multiple obstacles
                new DifficultyScoreAnchor
                {
                    score = 21, tier = DifficultyTier.Normal, bandLabel = "NORMAL",
                    obstacleSpeedUnitsPerSec = 1.93f, speedMultiplier = 0.905f, safeGapPercent = 0.590f,
                    gateSpacing = 4.82f, blueSquareChance = 0.60f, heightVariationAmount = 0.65f,
                    brickDriftSpeed = 0.44f, brickDriftAmplitude = 0.28f,
                    sideGapBias = 0.44f, minReactionTime = 0.75f,
                    weightB_OffsetBricks = 0.24f, weightC_ShortAndLong = 0.34f, weightD_MovingBricks = 0.42f
                },
                new DifficultyScoreAnchor
                {
                    score = 40, tier = DifficultyTier.Normal, bandLabel = "NORMAL",
                    obstacleSpeedUnitsPerSec = 2.40f, speedMultiplier = 0.985f, safeGapPercent = 0.518f,
                    gateSpacing = 4.65f, blueSquareChance = 0.58f, heightVariationAmount = 0.90f,
                    brickDriftSpeed = 0.68f, brickDriftAmplitude = 0.36f,
                    sideGapBias = 0.52f, minReactionTime = 0.67f,
                    weightB_OffsetBricks = 0.14f, weightC_ShortAndLong = 0.34f, weightD_MovingBricks = 0.52f
                },
                // Score 41–60: HARD — moving horizontal bricks, narrower passages, multiple squares, faster movement
                new DifficultyScoreAnchor
                {
                    score = 41, tier = DifficultyTier.Intermediate, bandLabel = "HARD",
                    obstacleSpeedUnitsPerSec = 2.43f, speedMultiplier = 0.99f, safeGapPercent = 0.514f,
                    gateSpacing = 4.64f, blueSquareChance = 0.55f, heightVariationAmount = 0.94f,
                    brickDriftSpeed = 0.72f, brickDriftAmplitude = 0.38f,
                    sideGapBias = 0.56f, minReactionTime = 0.66f,
                    weightC_ShortAndLong = 0.22f, weightD_MovingBricks = 0.38f, weightE_NarrowPassages = 0.40f
                },
                new DifficultyScoreAnchor
                {
                    score = 60, tier = DifficultyTier.Intermediate, bandLabel = "HARD",
                    obstacleSpeedUnitsPerSec = 2.86f, speedMultiplier = 1.065f, safeGapPercent = 0.464f,
                    gateSpacing = 4.55f, blueSquareChance = 0.55f, heightVariationAmount = 1.0f,
                    brickDriftSpeed = 0.90f, brickDriftAmplitude = 0.42f,
                    sideGapBias = 0.64f, minReactionTime = 0.60f,
                    weightC_ShortAndLong = 0.14f, weightD_MovingBricks = 0.36f, weightE_NarrowPassages = 0.50f
                },
                // Score 61–100: VERY HARD — moving + static combos, disappearing bricks, complex 3-section passages
                new DifficultyScoreAnchor
                {
                    score = 61, tier = DifficultyTier.HardExpert, bandLabel = "VERY HARD",
                    obstacleSpeedUnitsPerSec = 2.89f, speedMultiplier = 1.07f, safeGapPercent = 0.460f,
                    gateSpacing = 4.54f, blueSquareChance = 0.55f, heightVariationAmount = 1.0f,
                    brickDriftSpeed = 0.93f, brickDriftAmplitude = 0.43f,
                    disappearingChance = 0.45f, rotatingChance = 0.30f, rotationSpeedDeg = 72f,
                    sideGapBias = 0.66f, minReactionTime = 0.59f,
                    weightC_ShortAndLong = 0.10f, weightD_MovingBricks = 0.24f, weightE_NarrowPassages = 0.30f, weightF_MovingAndDisappearing = 0.36f
                },
                new DifficultyScoreAnchor
                {
                    score = 100, tier = DifficultyTier.HardExpert, bandLabel = "VERY HARD",
                    obstacleSpeedUnitsPerSec = 3.40f, speedMultiplier = 1.16f, safeGapPercent = 0.405f,
                    gateSpacing = 4.48f, blueSquareChance = 0.55f, heightVariationAmount = 1.0f,
                    brickDriftSpeed = 1.10f, brickDriftAmplitude = 0.46f,
                    disappearingChance = 0.54f, rotatingChance = 0.42f, rotationSpeedDeg = 88f,
                    sideGapBias = 0.72f, minReactionTime = 0.54f,
                    weightD_MovingBricks = 0.20f, weightE_NarrowPassages = 0.35f, weightF_MovingAndDisappearing = 0.45f
                },
                // Score 101+: MASTER — continuous unique combinations, dynamic obstacle movement, endless mastery
                new DifficultyScoreAnchor
                {
                    score = 101, tier = DifficultyTier.Master, bandLabel = "MASTER",
                    obstacleSpeedUnitsPerSec = 3.43f, speedMultiplier = 1.165f, safeGapPercent = 0.403f,
                    gateSpacing = 4.47f, blueSquareChance = 0.55f, heightVariationAmount = 1.0f,
                    brickDriftSpeed = 1.12f, brickDriftAmplitude = 0.46f,
                    disappearingChance = 0.55f, rotatingChance = 0.45f, rotationSpeedDeg = 92f,
                    sideGapBias = 0.74f, minReactionTime = 0.53f,
                    weightD_MovingBricks = 0.20f, weightE_NarrowPassages = 0.35f, weightF_MovingAndDisappearing = 0.45f
                },
                new DifficultyScoreAnchor
                {
                    score = 160, tier = DifficultyTier.Master, bandLabel = "MASTER",
                    obstacleSpeedUnitsPerSec = 3.68f, speedMultiplier = 1.22f, safeGapPercent = 0.38f,
                    gateSpacing = 4.45f, blueSquareChance = 0.55f, heightVariationAmount = 1.0f,
                    brickDriftSpeed = 1.20f, brickDriftAmplitude = 0.46f,
                    disappearingChance = 0.58f, rotatingChance = 0.50f, rotationSpeedDeg = 98f,
                    sideGapBias = 0.78f, minReactionTime = 0.52f,
                    weightD_MovingBricks = 0.18f, weightE_NarrowPassages = 0.37f, weightF_MovingAndDisappearing = 0.45f
                }
            };
        }
    }
}
