using System;
using UnityEngine;

namespace AmazingBricks
{
    /// <summary>
    /// Per-score obstacle placement parameters evaluated continuously for every single score (0, 1, 2, 3, ...).
    /// </summary>
    [Serializable]
    public struct BrickLevelRule
    {
        public string label;
        public int minScore;
        [Range(0.34f, 0.72f)] public float minPassageFraction;
        [Range(0.34f, 0.72f)] public float maxPassageFraction;
        public float verticalSpacing;
        public bool allowSmallSquares;
        public bool allowDualSquares;
        public bool allowCenterBricks;
        public bool allowAlternatingWidths;
        public bool allowMovingSquares;
        public bool allowMovingRectangles;
        public bool allowDisappearing;
    }

    /// <summary>
    /// Single-source ScriptableObject configuration for the original Amazing Bricks obstacle system:
    /// dark muted purple minimalist flat rectangular bars &amp; small squares, calibrated proportions,
    /// safe-passage fairness guards, and continuous per-score progression (0, 1, 2, 3, ...).
    /// </summary>
    [CreateAssetMenu(fileName = "BrickPatternConfig", menuName = "Amazing Bricks/Brick Pattern Config")]
    public class BrickPatternConfig : ScriptableObject
    {
        public const string ResourcePath = "BrickPatternConfig";

        /// <summary>Canonical dark muted purple colour (#5D4873) for all original Amazing Bricks obstacles.</summary>
        public static readonly Color DefaultObstaclePurple = new Color(0.365f, 0.282f, 0.451f, 1f);

        [Header("Virtual Grid Geometry")]
        [Tooltip("Number of virtual horizontal columns across the playfield width.")]
        [Range(6, 12)] public int gridColumns = 8;
        [Tooltip("Number of virtual sub-rows between consecutive horizontal formations.")]
        [Range(2, 5)] public int gridRowsPerFormation = 3;
        [Tooltip("Reference horizontal playfield width in world units (9:16 at ortho 5.0 = 5.625).")]
        public float playfieldWidth = 5.625f;

        [Header("Original Brick Dimensions (Minimalist Flat Rectangular + Small Square)")]
        [Tooltip("Consistent visual thickness of all opposing horizontal rectangular bricks (~1.17x square size).")]
        public float horizontalBrickThickness = 0.54f;
        [Tooltip("Compact square obstacle size placed above, below, and between horizontal rows (~8.2% playfield width).")]
        public float smallSquareSize = 0.46f;
        [Tooltip("Minimum visible width of an opposing horizontal edge brick (world units).")]
        public float minSideBarWidth = 0.50f;
        [Tooltip("Minimum horizontal brick width (in grid columns).")]
        [Range(1, 3)] public int minHorizontalWidthColumns = 1;
        [Tooltip("Maximum horizontal brick width (in grid columns).")]
        [Range(3, 6)] public int maxHorizontalWidthColumns = 5;
        [Tooltip("Crisp micro collider inset (world units) for accurate, fair flat-rectangle collisions.")]
        [Range(0f, 0.08f)] public float colliderInset = 0.02f;

        [Header("Original Dark Muted Purple Obstacle Palette")]
        [Tooltip("Render all gameplay obstacles as crisp flat sharp-cornered dark muted purple shapes.")]
        public bool useFlatMinimalistVisuals = true;
        public Color obstaclePurple = new Color(0.365f, 0.282f, 0.451f, 1f); // #5D4873 Dark Muted Purple
        public Color pastelPurple = new Color(0.365f, 0.282f, 0.451f, 1f);
        public Color pastelMint = new Color(0.365f, 0.282f, 0.451f, 1f);
        public Color pastelBlue = new Color(0.365f, 0.282f, 0.451f, 1f);
        [Tooltip("Number of consecutive formations per theme group.")]
        [Range(1, 5)] public int formationsPerTheme = 1;

        [Header("Safe Passage & Fairness Guards")]
        public float minSafePassageWidth = 2.00f;
        public float safetyMargin = 0.14f;
        public float maxPathSlope = 0.65f;
        public float minVerticalClearance = 0.68f;
        public float minReactionTime = 0.52f;
        public float maxObstacleLinearSpeed = 0.65f;

        [Header("Legacy Serialized Rules (Runtime uses Continuous Per-Score Evaluation)")]
        public BrickLevelRule[] levelRules = DefaultLevelRules();

        public float PlayfieldHalfWidth => playfieldWidth * 0.5f;
        public float ColumnWidth => playfieldWidth / Mathf.Max(4, gridColumns);

        /// <summary>Returns the canonical dark muted purple colour for all gameplay obstacles.</summary>
        public Color GetObstacleColor()
        {
            return obstaclePurple.a > 0.01f ? obstaclePurple : DefaultObstaclePurple;
        }

        /// <summary>Returns the obstacle colour for a theme index (always dark muted purple in original mode).</summary>
        public Color GetThemeColor(int themeIndex)
        {
            if (useFlatMinimalistVisuals)
            {
                return GetObstacleColor();
            }

            int idx = ((themeIndex % 3) + 3) % 3;
            switch (idx)
            {
                case 0: return pastelPurple;
                case 1: return pastelMint;
                default: return pastelBlue;
            }
        }

        /// <summary>Every score (0, 1, 2, 3, ...) is its own distinct 1-based stage/arrangement.</summary>
        public static int GetLevelForScore(int score) => Mathf.Max(0, score) + 1;

        /// <summary>
        /// Evaluates continuous per-score placement rules for any score 0, 1, 2, 3, ...
        /// Every single score tightens smoothly: Score 0–5 Easy -> 6–15 Easy-Medium -> 16–30 Medium -> 31+ Gradual Escalation.
        /// Never stalls on flat multi-score plateaus or stale serialized band overrides.
        /// </summary>
        public BrickLevelRule EvaluateRuleForScore(int score)
        {
            int s = Mathf.Max(0, score);
            float passageCenterFrac = ComputePerScorePassageFraction(s);
            float spacing = ComputePerScoreSpacing(s);

            return new BrickLevelRule
            {
                label = $"Score {s}",
                minScore = s,
                minPassageFraction = Mathf.Clamp(passageCenterFrac - 0.012f, 0.356f, 0.48f),
                maxPassageFraction = Mathf.Clamp(passageCenterFrac + 0.012f, 0.362f, 0.49f),
                verticalSpacing = spacing,
                allowSmallSquares = true,
                allowDualSquares = true,
                allowCenterBricks = false,
                allowAlternatingWidths = true,
                allowMovingSquares = s >= DifficultyConfig.ScoreNormalStart,
                allowMovingRectangles = s >= DifficultyConfig.ScoreIntermediateStart,
                allowDisappearing = false
            };
        }

        /// <summary>Smooth monotonic per-score passage width fraction matching the reference video proportions.</summary>
        public static float ComputePerScorePassageFraction(int score)
        {
            int s = Mathf.Max(0, score);
            if (s <= 5)
            {
                // Easy (0..5): 0.455 -> 0.425 (~2.56u -> 2.39u)
                return Mathf.Lerp(0.455f, 0.425f, s / 5f);
            }
            if (s <= 15)
            {
                // Easy-Medium (6..15): 0.422 -> 0.394 (~2.37u -> 2.22u)
                return Mathf.Lerp(0.422f, 0.394f, (s - 6) / 9f);
            }
            if (s <= 30)
            {
                // Medium (16..30): 0.392 -> 0.370 (~2.20u -> 2.08u)
                return Mathf.Lerp(0.392f, 0.370f, (s - 16) / 14f);
            }

            // 31+ Gradual Escalation: 0.369 -> 0.356 floor (~2.08u -> 2.00u, never below physical safety floor)
            float t = Mathf.Clamp01((s - 31) / 89f);
            return Mathf.Lerp(0.369f, 0.356f, t);
        }

        /// <summary>Smooth monotonic per-score vertical row spacing.</summary>
        public static float ComputePerScoreSpacing(int score)
        {
            int s = Mathf.Max(0, score);
            if (s <= 5) return Mathf.Lerp(4.52f, 4.47f, s / 5f);
            if (s <= 15) return Mathf.Lerp(4.46f, 4.38f, (s - 6) / 9f);
            if (s <= 30) return Mathf.Lerp(4.37f, 4.30f, (s - 16) / 14f);
            float t = Mathf.Clamp01((s - 31) / 89f);
            return Mathf.Lerp(4.29f, 4.22f, t);
        }

        public void ResetToDefaults()
        {
            gridColumns = 8;
            gridRowsPerFormation = 3;
            playfieldWidth = 5.625f;
            horizontalBrickThickness = 0.54f;
            smallSquareSize = 0.46f;
            minSideBarWidth = 0.50f;
            minHorizontalWidthColumns = 1;
            maxHorizontalWidthColumns = 5;
            colliderInset = 0.02f;
            useFlatMinimalistVisuals = true;
            obstaclePurple = DefaultObstaclePurple;
            pastelPurple = DefaultObstaclePurple;
            pastelMint = DefaultObstaclePurple;
            pastelBlue = DefaultObstaclePurple;
            formationsPerTheme = 1;
            minSafePassageWidth = 2.00f;
            safetyMargin = 0.14f;
            maxPathSlope = 0.65f;
            minVerticalClearance = 0.68f;
            minReactionTime = 0.52f;
            maxObstacleLinearSpeed = 0.65f;
            levelRules = DefaultLevelRules();
        }

        public static BrickLevelRule[] DefaultLevelRules()
        {
            return new[]
            {
                new BrickLevelRule
                {
                    label = "Per-Score Continuous (0+)",
                    minScore = 0,
                    minPassageFraction = 0.356f,
                    maxPassageFraction = 0.455f,
                    verticalSpacing = 4.52f,
                    allowSmallSquares = true,
                    allowDualSquares = true,
                    allowCenterBricks = false,
                    allowAlternatingWidths = true,
                    allowMovingSquares = true,
                    allowMovingRectangles = true,
                    allowDisappearing = false
                }
            };
        }
    }
}
