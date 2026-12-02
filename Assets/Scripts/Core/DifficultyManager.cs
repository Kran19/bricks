using System;
using UnityEngine;

namespace AmazingBricks
{
    /// <summary>
    /// Endless score-based difficulty manager backed by <see cref="DifficultyConfig"/>.
    /// Adjusts brick positions, gap size, brick movement, obstacle combinations, and reaction window
    /// continuously from the player's current score (0–10 Very Easy -> 101+ Master) while enforcing
    /// physical gap and reaction-time fairness floors.
    /// </summary>
    public class DifficultyManager : MonoBehaviour
    {
        [SerializeField] private GameConfig config;
        [SerializeField] private DifficultyConfig difficultyConfig;

        private DifficultyProfile _profile;
        private DifficultyConfig _fallbackConfig;

        public int CurrentScore { get; private set; }
        public int CurrentLevel => BrickPatternConfig.GetLevelForScore(CurrentScore);
        public DifficultyTier CurrentTier => _profile.tier;
        public DifficultyStage CurrentStage => _profile.stage;
        public DifficultyProfile Profile => _profile;
        public float SpeedMultiplier => _profile.speedMultiplier;
        public float ObstacleSpeedUnitsPerSec => _profile.obstacleSpeedUnitsPerSec;
        public float SafeGapPercent => _profile.safeGapPercent;
        public ObstacleMechanicFlags UnlockedMechanics => _profile.unlockedMechanics;
        public DifficultyConfig Difficulty => ResolveConfig();

        /// <summary>0..1 across the endless progression curve (Score 0 -> plateauScore).</summary>
        public float DifficultyNormalized
        {
            get
            {
                DifficultyConfig d = ResolveConfig();
                return Mathf.Clamp01(CurrentScore / (float)Mathf.Max(1, d.plateauScore));
            }
        }

        /// <summary>Raised when the player crosses into a higher score difficulty band (11, 21, 41, 61, 101).</summary>
        public event Action<DifficultyTier, DifficultyTier> OnBandChanged;

        /// <summary>Legacy stage event kept in sync with <see cref="OnBandChanged"/>.</summary>
        public event Action<DifficultyStage, DifficultyStage> OnStageChanged;

        public void Initialize(GameConfig gameConfig, DifficultyConfig difficulty = null)
        {
            if (gameConfig != null) config = gameConfig;
            if (difficulty != null) difficultyConfig = difficulty;
            ResetDifficulty();
        }

        public void ResetDifficulty()
        {
            CurrentScore = 0;
            _profile = Evaluate(0);
        }

        public void UpdateDifficultyForScore(int score)
        {
            CurrentScore = Mathf.Max(0, score);
            DifficultyTier prevTier = _profile.tier;
            DifficultyStage prevStage = _profile.stage;

            _profile = Evaluate(CurrentScore);

            if (_profile.tier != prevTier)
            {
                OnBandChanged?.Invoke(prevTier, _profile.tier);
            }

            if (_profile.stage != prevStage)
            {
                OnStageChanged?.Invoke(prevStage, _profile.stage);
            }
        }

        /// <summary>Evaluates the score-based profile and enforces reaction-time and physical gap guards.</summary>
        public DifficultyProfile Evaluate(int score)
        {
            float pfWidth = config != null ? config.playfieldWidth : 5.625f;
            DifficultyProfile p = ResolveConfig().Evaluate(score, pfWidth);

            float requiredReaction = Mathf.Max(p.minReactionTime, config != null ? config.minReactionTime : 0.52f);
            int guard = 0;
            while (ComputeReactionWindow(p.speedMultiplier) < requiredReaction && p.speedMultiplier > 0.75f && guard++ < 60)
            {
                p.speedMultiplier -= 0.01f;
            }

            float minPhysicalGap = ComputeMinimumPhysicalGap();
            if (p.gapWidth < minPhysicalGap)
            {
                p.gapWidth = minPhysicalGap;
                p.safeGapPercent = p.gapWidth / Mathf.Max(0.1f, pfWidth);
            }

            return p;
        }

        public float ComputeMinimumPhysicalGap()
        {
            float playerExtent = config != null ? config.PlayerCollisionHalfExtent : 0.232f;
            float barHeight = config != null ? config.gateBarHeight : 0.62f;
            JumpKinematics k = JumpKinematics.FromConfig(config, 1f);
            float crossDx = k.HorizontalTravelThroughBand(barHeight + 2f * playerExtent);
            float tolerance = config != null ? config.corridorTolerance : 0.52f;
            return Mathf.Max(2f * playerExtent + crossDx, 2f * (playerExtent + tolerance)) + 0.15f;
        }

        public float ComputeReactionWindow(float speedMultiplier)
        {
            JumpKinematics k = JumpKinematics.FromConfig(config, speedMultiplier);
            float ortho = config != null ? config.baseOrthographicSize : 5f;
            float offset = config != null ? config.cameraFollowOffsetY : 1.4f;
            float playerHalf = config != null ? config.PlayerCollisionHalfExtent : 0.232f;
            float visibleAbove = ortho + offset - playerHalf;
            float fastTapInterval = config != null ? config.fastTapInterval : 0.12f;
            float climb = Mathf.Max(0.01f, k.ClimbSpeed(fastTapInterval));
            return visibleAbove / climb;
        }

        public float GetGapWidth() => _profile.gapWidth;
        public float GetVerticalGateSpacing() => _profile.gateSpacing;
        public float GetSmallBrickDriftSpeed(int gateIndex) => _profile.brickDriftSpeed;
        public float GetSmallBrickDriftAmplitude() => _profile.brickDriftAmplitude;

        private DifficultyConfig ResolveConfig()
        {
            if (difficultyConfig != null) return difficultyConfig;
            if (_fallbackConfig == null)
            {
                _fallbackConfig = Resources.Load<DifficultyConfig>(DifficultyConfig.ResourcePath);
                if (_fallbackConfig == null)
                {
                    _fallbackConfig = ScriptableObject.CreateInstance<DifficultyConfig>();
                    _fallbackConfig.hideFlags = HideFlags.DontSave;
                }
            }

            return _fallbackConfig;
        }
    }
}
