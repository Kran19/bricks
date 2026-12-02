using System;
using UnityEngine;

namespace AmazingBricks
{
    public enum RewardMedalType
    {
        None = 0,
        Bronze = 1,
        Silver = 2,
        Gold = 3,
        Platinum = 4
    }

    [Serializable]
    public struct RewardThreshold
    {
        public RewardMedalType medalType;
        public int minScore;
        public string displayName;
    }

    [CreateAssetMenu(fileName = "GameConfig", menuName = "Amazing Bricks/Game Config")]
    public class GameConfig : ScriptableObject
    {
        [Header("Visual Palette (Pure Minimalist Pastel Theme)")]
        public Color backgroundColor = Color.white;                                 // #FFFFFF Pure White Background
        public Color cardSurfaceColor = Color.white;                                // #FFFFFF Elevated Card
        public Color cardBorderColor = new Color(0.898f, 0.886f, 0.929f, 1f);       // #E5E2ED Hairline Border
        public Color playerColor = new Color(0.078f, 0.078f, 0.094f, 1f);           // #141418 Crisp Black Diamond
        public Color obstaclePurpleColor = new Color(0.365f, 0.282f, 0.451f, 1f);   // #5D4873 Original Dark Muted Purple
        public Color pastelPurpleColor = new Color(0.365f, 0.282f, 0.451f, 1f);     // #5D4873 Dark Muted Purple
        public Color lightMintGreenColor = new Color(0.365f, 0.282f, 0.451f, 1f);   // Synced to Dark Muted Purple in gameplay
        public Color smallBlueBrickColor = new Color(0.365f, 0.282f, 0.451f, 1f);   // Synced to Dark Muted Purple in gameplay
        public Color playButtonColor = new Color(0.471f, 0.784f, 0.392f, 1f);       // #78C864 Fresh Green
        public Color playButtonShadowColor = new Color(0.333f, 0.643f, 0.267f, 1f); // #55A444
        public Color rateButtonColor = new Color(0.933f, 0.424f, 0.231f, 1f);       // #EE6C3B Vibrant Orange
        public Color rateButtonShadowColor = new Color(0.788f, 0.302f, 0.133f, 1f); // #C94D22
        public Color homeButtonColor = new Color(0.478f, 0.608f, 0.961f, 1f);       // #7A9BF5 Soft Periwinkle
        public Color homeButtonShadowColor = new Color(0.345f, 0.475f, 0.824f, 1f); // #5879D2
        public Color shareButtonColor = new Color(0.369f, 0.761f, 0.949f, 1f);      // #5EC2F2 Sky Aqua
        public Color shareButtonShadowColor = new Color(0.239f, 0.616f, 0.808f, 1f);// #3D9DCE
        public Color newBestBadgeColor = new Color(0.969f, 0.725f, 0.157f, 1f);     // #F7B928 Warm Gold
        public Color redAccentColor = new Color(0.929f, 0.369f, 0.329f, 1f);        // #ED5E54
        public Color primaryTextColor = new Color(0.137f, 0.129f, 0.161f, 1f);      // #232129 Charcoal Slate
        public Color subtleTextColor = new Color(0.478f, 0.459f, 0.529f, 1f);       // #7A7587 Thin Grey Ink

        [Header("Playfield & Camera")]
        [Tooltip("Reference horizontal playfield width in world units (9:16 at ortho size 5.0 = 5.625).")]
        public float playfieldWidth = 5.625f;
        public float baseOrthographicSize = 5.0f;
        public float cameraFollowOffsetY = 1.4f;
        public float cameraSmoothTime = 0.14f;
        public float fallOutBottomMargin = 0.65f;

        [Header("Player Physics (One-Touch Diagonal Jump)")]
        public float playerSquareSize = 0.42f;
        [Tooltip("Forgiving inner hitbox scale (0.78 insets ~11% inside visual diamond tips so near-misses feel fair).")]
        [Range(0.65f, 0.95f)] public float playerColliderScale = 0.78f;
        public float jumpVerticalVelocity = 8.4f;
        public float jumpHorizontalVelocity = 3.35f;
        public float gravityScale = 2.95f;
        public float maxFallSpeed = 13.5f;
        public Vector2 playerStartPosition = new Vector2(0f, -3.20f);

        [Header("Obstacle Layout & Spawning")]
        [Tooltip("Height of the very first gate so two horizontal pairs and multiple small squares appear immediately at Score 0.")]
        public float firstGateY = -1.20f;
        public float gateBarHeight = 0.54f;
        public float smallBrickSize = 0.46f;
        [Tooltip("Crisp micro collider inset (world units) for accurate flat-rectangle hitboxes.")]
        [Range(0f, 0.08f)] public float brickColliderInset = 0.02f;
        public float baseVerticalGateSpacing = 4.52f;
        public float minVerticalGateSpacing = 4.22f;
        public float baseGapWidth = 2.56f;
        public float minGapWidth = 2.00f;
        public float minSideBarWidth = 0.50f;
        [Tooltip("Minimum vertical clearance above the player's current Y before a gate may spawn (never spawns on player).")]
        public float minSpawnClearanceAbovePlayer = 1.95f;
        public int gatesPerColorTheme = 2;
        public float spawnAheadBuffer = 14.0f;
        public float despawnBelowBuffer = 7.5f;

        [Header("Difficulty Progression (legacy linear curve — superseded by DifficultyConfig)")]
        public int maxDifficultyScore = 40;
        public int movingBrickUnlockScore = 12;
        public float maxSmallBrickDriftSpeed = 1.05f;
        public float smallBrickDriftAmplitude = 0.55f;

        [Header("Fairness & Pattern Validation")]
        [Tooltip("Extra half-width (beyond the player's own half-extent) of the guaranteed flight corridor between consecutive gaps.")]
        public float corridorTolerance = 0.36f;
        [Tooltip("Maximum horizontal shift between consecutive gap centres per unit of vertical gate spacing.")]
        public float maxPathSlope = 0.65f;
        [Tooltip("Optional number of initial brick-free gates. 0 = static bricks appear right from Score 0.")]
        public int onboardingOpenGates = 0;
        [Tooltip("Minimum seconds between an obstacle appearing on screen and the player reaching it at fast tapping.")]
        public float minReactionTime = 0.52f;
        [Tooltip("Fastest comfortable human tap interval used by the reaction-time validation.")]
        public float fastTapInterval = 0.12f;
        [Tooltip("Obstacle RNG seed. 0 = new random seed every run.")]
        public int obstacleSeed = 0;

        /// <summary>Half-extent of the rotated diamond collider in world units.</summary>
        public float PlayerCollisionHalfExtent => playerSquareSize * Mathf.Clamp(playerColliderScale, 0.65f, 0.95f) * 0.70710678f;

        [Header("Input")]
        [Tooltip("Taps closer together than this (seconds) are treated as one (filters touch bounce / duplicate events).")]
        public float minInputInterval = 0.045f;

        [Header("Performance")]
        [Tooltip("Obstacle gates created up-front so no GameObjects are instantiated during active gameplay.")]
        public int obstaclePoolPrewarm = 12;
        public int targetFrameRate = 60;

        [Header("Feedback")]
        public bool hapticsDefaultEnabled = true;
        [Range(0f, 1f)] public float sfxVolume = 0.85f;
        [Range(0f, 1f)] public float musicVolume = 0.32f;
        [Tooltip("Random pitch variation applied to the jump sound (± value).")]
        [Range(0f, 0.2f)] public float jumpPitchVariation = 0.06f;
        [Tooltip("Haptic pulse durations in milliseconds (Android) / impact style (iOS).")]
        public int hapticScoreMs = 12;
        public int hapticCollisionMs = 45;
        public int hapticRecordMs = 25;

        [Header("Tutorial")]
        [Tooltip("Points the player must score once before in-game coaching hints stop appearing.")]
        public int tutorialCompletionScore = 3;
        [Tooltip("Show the minimalist TAP ready overlay before the first jump of each run.")]
        public bool showReadyTutorialBeforeFirstTap = true;

        [Header("Configurable Reward Medal Thresholds")]
        public RewardThreshold[] rewardThresholds = new RewardThreshold[]
        {
            new RewardThreshold { medalType = RewardMedalType.Bronze, minScore = 5, displayName = "Bronze" },
            new RewardThreshold { medalType = RewardMedalType.Silver, minScore = 10, displayName = "Silver" },
            new RewardThreshold { medalType = RewardMedalType.Gold, minScore = 15, displayName = "Gold" },
            new RewardThreshold { medalType = RewardMedalType.Platinum, minScore = 30, displayName = "Platinum" }
        };

        [Header("Mobile Store Links")]
        public string androidStoreUrl = "https://play.google.com/store/apps/details?id=com.amazingbricks.game";
        public string iosStoreUrl = "https://apps.apple.com/app/amazing-bricks";

        public float PlayfieldHalfWidth => playfieldWidth * 0.5f;

        public RewardMedalType EvaluateRewardMedal(int score)
        {
            RewardMedalType awarded = RewardMedalType.None;
            int highestThresholdMet = int.MinValue;

            if (rewardThresholds == null)
            {
                return awarded;
            }

            for (int i = 0; i < rewardThresholds.Length; i++)
            {
                RewardThreshold tier = rewardThresholds[i];
                if (score >= tier.minScore && tier.minScore >= highestThresholdMet)
                {
                    highestThresholdMet = tier.minScore;
                    awarded = tier.medalType;
                }
            }

            return awarded;
        }

        public Color GetObstacleColorForGateIndex(int gateIndex)
        {
            return obstaclePurpleColor.a > 0.01f ? obstaclePurpleColor : BrickPatternConfig.DefaultObstaclePurple;
        }

        /// <summary>0 = purple band, 1 = mint band.</summary>
        public int GetObstacleThemeIndex(int gateIndex)
        {
            int bandSize = Mathf.Max(1, gatesPerColorTheme);
            return (Mathf.Max(0, gateIndex) / bandSize) % 2;
        }

        /// <summary>Progress from the current medal tier toward the next one (for the reward preview).</summary>
        public RewardProgress GetRewardProgress(int score)
        {
            RewardProgress progress = new RewardProgress
            {
                current = EvaluateRewardMedal(score),
                next = RewardMedalType.None,
                hasNext = false,
                fraction = 1f
            };

            if (rewardThresholds == null || rewardThresholds.Length == 0)
            {
                return progress;
            }

            int prevThreshold = 0;
            int nextThreshold = int.MaxValue;
            for (int i = 0; i < rewardThresholds.Length; i++)
            {
                int min = rewardThresholds[i].minScore;
                if (min <= score)
                {
                    prevThreshold = Mathf.Max(prevThreshold, min);
                }
                else if (min < nextThreshold)
                {
                    nextThreshold = min;
                    progress.next = rewardThresholds[i].medalType;
                }
            }

            if (nextThreshold != int.MaxValue)
            {
                progress.hasNext = true;
                progress.nextThreshold = nextThreshold;
                float span = Mathf.Max(1, nextThreshold - prevThreshold);
                progress.fraction = Mathf.Clamp01((score - prevThreshold) / span);
            }

            return progress;
        }
    }

    public struct RewardProgress
    {
        public RewardMedalType current;
        public RewardMedalType next;
        public bool hasNext;
        public int nextThreshold;
        public float fraction;
    }
}
