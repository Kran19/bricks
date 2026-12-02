using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmazingBricks
{
    /// <summary>Immutable summary of a finished run (used by the Game Over screen and tests).</summary>
    public struct RunSummary
    {
        public int score;
        public int bestScore;
        public int previousBest;
        public bool isNewBest;
        public RewardMedalType medal;
    }

    /// <summary>
    /// Live and best score. Points are only awarded through <see cref="TryAddPointForGate"/> (a validated,
    /// de-duplicated gameplay event). The best score is tracked in memory during a run and persisted at safe
    /// moments (<see cref="CommitBestScore"/>: game over, pause, app suspend) so no disk I/O happens mid-run.
    /// </summary>
    public class ScoreManager : MonoBehaviour
    {
        [SerializeField] private GameConfig config;

        private SaveManager _saveManager;
        private readonly HashSet<int> _scoredGateIds = new HashSet<int>();
        private bool _bestDirty;

        public int CurrentScore { get; private set; }
        public int BestScore { get; private set; }
        /// <summary>Best score at the start of the current run.</summary>
        public int BestAtRunStart { get; private set; }
        public bool IsNewBestThisRun { get; private set; }

        public event Action<int> OnScoreChanged;
        public event Action<int> OnBestScoreChanged;
        /// <summary>Raised once per run, the moment the previous best is first beaten (only if a best existed).</summary>
        public event Action<int> OnNewRecord;

        public void Initialize(GameConfig gameConfig, SaveManager saveManager)
        {
            if (gameConfig != null) config = gameConfig;
            _saveManager = saveManager;
            BestScore = _saveManager != null ? _saveManager.BestScore : 0;
            BestAtRunStart = BestScore;
            CurrentScore = 0;
            IsNewBestThisRun = false;
            _bestDirty = false;
            _scoredGateIds.Clear();

            OnScoreChanged?.Invoke(CurrentScore);
            OnBestScoreChanged?.Invoke(BestScore);
        }

        public void ResetCurrentScore()
        {
            CommitBestScore();
            CurrentScore = 0;
            BestAtRunStart = BestScore;
            IsNewBestThisRun = false;
            _scoredGateIds.Clear();
            OnScoreChanged?.Invoke(CurrentScore);
        }

        /// <summary>Awards exactly one point per gate id. Returns false for duplicates.</summary>
        public bool TryAddPointForGate(int gateInstanceId)
        {
            if (!_scoredGateIds.Add(gateInstanceId))
            {
                return false;
            }

            AddPoint();
            return true;
        }

        private void AddPoint()
        {
            CurrentScore++;
            OnScoreChanged?.Invoke(CurrentScore);

            if (CurrentScore > BestScore)
            {
                bool firstTimeThisRun = !IsNewBestThisRun;
                BestScore = CurrentScore;
                IsNewBestThisRun = true;
                _bestDirty = true;
                OnBestScoreChanged?.Invoke(BestScore);
                if (firstTimeThisRun && BestAtRunStart > 0)
                {
                    OnNewRecord?.Invoke(BestScore);
                }
            }
        }

        /// <summary>Writes the best score to persistent storage if it changed.</summary>
        public void CommitBestScore()
        {
            if (!_bestDirty) return;
            _bestDirty = false;
            _saveManager?.SetBestScore(BestScore);
        }

        public RunSummary BuildRunSummary()
        {
            return new RunSummary
            {
                score = CurrentScore,
                bestScore = BestScore,
                previousBest = BestAtRunStart,
                isNewBest = IsNewBestThisRun && CurrentScore > 0,
                medal = GetCurrentRewardMedal()
            };
        }

        public RewardMedalType GetRewardMedalForScore(int score)
        {
            return config != null ? config.EvaluateRewardMedal(score) : RewardMedalType.None;
        }

        public RewardMedalType GetCurrentRewardMedal() => GetRewardMedalForScore(CurrentScore);
        public RewardMedalType GetBestRewardMedal() => GetRewardMedalForScore(BestScore);
    }
}
