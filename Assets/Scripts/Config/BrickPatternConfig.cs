using System;
using UnityEngine;

namespace AmazingBricks
{
    /// <summary>
    /// Level progression band descriptor for reference-accurate Amazing Bricks obstacle placement
    /// (Level 1 -> Level 2–3 -> Level 4–6 -> Level 7–10 -> Level 11+).
    /// </summary>
    [Serializable]
    public struct BrickLevelRule
    {
        public string label;
        public int minScore;
        [Range(0.38f, 0.76f)] public float minPassageFraction;
        [Range(0.38f, 0.76f)] public float maxPassageFraction;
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
    /// ScriptableObject configuration for the virtual-grid staggered Amazing Bricks placement system.
    /// </summary>
    [CreateAssetMenu(fileName = "BrickPatternConfig", menuName = "Amazing Bricks/Brick Pattern Config")]
    public class BrickPatternConfig : ScriptableObject
    {
        public const string ResourcePath = "BrickPatternConfig";

        [Header("Virtual Grid Geometry")]
        [Tooltip("Number of virtual horizontal columns across the playfield width.")]
        [Range(6, 12)] public int gridColumns = 8;
        [Tooltip("Number of virtual sub-rows between consecutive horizontal formations.")]
        [Range(2, 5)] public int gridRowsPerFormation = 3;
        [Tooltip("Reference horizontal playfield width in world units (9:16 at ortho 5.0 = 5.625).")]
        public float playfieldWidth = 5.625f;

        [Header("Brick Dimensions (Clean Thin Rectangular + Compact Square)")]
        [Tooltip("Consistent thin visual thickness of all horizontal rectangular bricks.")]
        public float horizontalBrickThickness = 0.50f;
        [Tooltip("Compact square obstacle size placed between horizontal formations.")]
        public float smallSquareSize = 0.42f;
        [Tooltip("Minimum horizontal brick width (in grid columns) for short rectangular bricks.")]
        [Range(1, 3)] public int minHorizontalWidthColumns = 2;
        [Tooltip("Maximum horizontal brick width (in grid columns) for wide rectangular bricks.")]
        [Range(3, 6)] public int maxHorizontalWidthColumns = 5;
        [Tooltip("Forgiving collider inset (world units) for rounded brick corners.")]
        [Range(0f, 0.08f)] public float colliderInset = 0.04f;

        [Header("Pastel Colour Palette (Blue, Purple, Mint)")]
        public Color pastelPurple = new Color(0.780f, 0.576f, 0.769f, 1f); // #C793C4
        public Color pastelMint = new Color(0.706f, 0.941f, 0.816f, 1f);   // #B4F0D0
        public Color pastelBlue = new Color(0.541f, 0.706f, 0.973f, 1f);   // #8AB4F8
        [Tooltip("Number of consecutive formations sharing one pastel theme before cycling to the next.")]
        [Range(1, 5)] public int formationsPerTheme = 2;

        [Header("Safe Passage & Fairness Guards")]
        public float minSafePassageWidth = 2.0f;
        public float safetyMargin = 0.14f;
        public float maxPathSlope = 0.68f;
        public float minVerticalClearance = 0.78f;
        public float minReactionTime = 0.52f;
        public float maxObstacleLinearSpeed = 0.90f;

        [Header("Level-by-Level Placement Rules")]
        public BrickLevelRule[] levelRules = DefaultLevelRules();

        public float PlayfieldHalfWidth => playfieldWidth * 0.5f;
        public float ColumnWidth => playfieldWidth / Mathf.Max(4, gridColumns);

        /// <summary>Returns the pastel color for a theme index (0 = Purple, 1 = Mint, 2 = Blue).</summary>
        public Color GetThemeColor(int themeIndex)
        {
            int idx = ((themeIndex % 3) + 3) % 3;
            switch (idx)
            {
                case 0: return pastelPurple;
                case 1: return pastelMint;
                default: return pastelBlue;
            }
        }

        /// <summary>Converts a score into a human-readable 1-based gameplay level (Level 1 -> Level 11+).</summary>
        public static int GetLevelForScore(int score)
        {
            int s = Mathf.Max(0, score);
            if (s < 3) return 1;      // Level 1: Score 0–2
            if (s < 7) return 2 + (s - 3) / 2; // Level 2–3: Score 3–6
            if (s < 15) return 4 + (s - 7) / 3; // Level 4–6: Score 7–14
            if (s < 25) return 7 + (s - 15) / 3; // Level 7–10: Score 15–24
            return 11 + (s - 25) / 5; // Level 11+: Score 25+
        }

        public BrickLevelRule EvaluateRuleForScore(int score)
        {
            if (levelRules == null || levelRules.Length == 0) levelRules = DefaultLevelRules();
            int safe = Mathf.Max(0, score);
            BrickLevelRule active = levelRules[0];
            for (int i = 0; i < levelRules.Length; i++)
            {
                if (safe >= levelRules[i].minScore) active = levelRules[i];
            }
            return active;
        }

        public void ResetToDefaults()
        {
            gridColumns = 8;
            gridRowsPerFormation = 3;
            playfieldWidth = 5.625f;
            horizontalBrickThickness = 0.50f;
            smallSquareSize = 0.42f;
            minHorizontalWidthColumns = 2;
            maxHorizontalWidthColumns = 5;
            colliderInset = 0.04f;
            pastelPurple = new Color(0.780f, 0.576f, 0.769f, 1f);
            pastelMint = new Color(0.706f, 0.941f, 0.816f, 1f);
            pastelBlue = new Color(0.541f, 0.706f, 0.973f, 1f);
            formationsPerTheme = 2;
            minSafePassageWidth = 2.0f;
            safetyMargin = 0.14f;
            maxPathSlope = 0.68f;
            minVerticalClearance = 0.78f;
            minReactionTime = 0.52f;
            maxObstacleLinearSpeed = 0.90f;
            levelRules = DefaultLevelRules();
        }

        public static BrickLevelRule[] DefaultLevelRules()
        {
            return new[]
            {
                // Level 1 (Score 0–2): few bricks, large gaps, simple staggered arrangements, slow movement, easy avoidance.
                new BrickLevelRule
                {
                    label = "Level 1 · Easy Staggered",
                    minScore = 0,
                    minPassageFraction = 0.62f,
                    maxPassageFraction = 0.72f,
                    verticalSpacing = 5.10f,
                    allowSmallSquares = false,
                    allowDualSquares = false,
                    allowCenterBricks = false,
                    allowAlternatingWidths = false,
                    allowMovingSquares = false,
                    allowMovingRectangles = false,
                    allowDisappearing = false
                },
                // Level 2–3 (Score 3–6): slightly more bricks, introduce small square obstacles, generous passages.
                new BrickLevelRule
                {
                    label = "Level 2–3 · Squares Introduced",
                    minScore = 3,
                    minPassageFraction = 0.58f,
                    maxPassageFraction = 0.68f,
                    verticalSpacing = 5.00f,
                    allowSmallSquares = true,
                    allowDualSquares = false,
                    allowCenterBricks = true,
                    allowAlternatingWidths = false,
                    allowMovingSquares = false,
                    allowMovingRectangles = false,
                    allowDisappearing = false
                },
                // Level 4–6 (Score 7–14): alternate rectangular brick positions, visibly different brick widths.
                new BrickLevelRule
                {
                    label = "Level 4–6 · Alternating Widths",
                    minScore = 7,
                    minPassageFraction = 0.54f,
                    maxPassageFraction = 0.64f,
                    verticalSpacing = 4.90f,
                    allowSmallSquares = true,
                    allowDualSquares = false,
                    allowCenterBricks = true,
                    allowAlternatingWidths = true,
                    allowMovingSquares = false,
                    allowMovingRectangles = false,
                    allowDisappearing = false
                },
                // Level 7–10 (Score 15–24): combine horizontal rectangular and square obstacles, moderate challenge.
                new BrickLevelRule
                {
                    label = "Level 7–10 · Combined Formations",
                    minScore = 15,
                    minPassageFraction = 0.48f,
                    maxPassageFraction = 0.58f,
                    verticalSpacing = 4.74f,
                    allowSmallSquares = true,
                    allowDualSquares = true,
                    allowCenterBricks = true,
                    allowAlternatingWidths = true,
                    allowMovingSquares = false,
                    allowMovingRectangles = false,
                    allowDisappearing = false
                },
                // Level 11+ (Score 25+): progressive moving squares, moving horizontal bars, disappearing bricks.
                new BrickLevelRule
                {
                    label = "Level 11+ · Progressive Challenge",
                    minScore = 25,
                    minPassageFraction = 0.38f,
                    maxPassageFraction = 0.52f,
                    verticalSpacing = 4.55f,
                    allowSmallSquares = true,
                    allowDualSquares = true,
                    allowCenterBricks = true,
                    allowAlternatingWidths = true,
                    allowMovingSquares = true,
                    allowMovingRectangles = true,
                    allowDisappearing = true
                }
            };
        }
    }
}
