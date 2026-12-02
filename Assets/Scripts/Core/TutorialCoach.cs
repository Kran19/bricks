namespace AmazingBricks
{
    public enum CoachStep
    {
        Inactive = 0,
        Climb = 1,
        ThroughGap = 2,
        Scoring = 3,
        Completed = 4
    }

    /// <summary>
    /// Interactive first-play tutorial shown as in-game hints (gameplay never stops):
    /// 1) keep tapping to climb, 2) fly through the gap, 3) every gate is +1, avoid bricks.
    /// Completes once the player scores <see cref="GameConfig.tutorialCompletionScore"/> points in one run and is
    /// never shown again after that (experienced players are not interrupted).
    /// </summary>
    public sealed class TutorialCoach
    {
        public const string HintClimb = "TAP LEFT OR RIGHT · KEEP TAPPING TO CLIMB";
        public const string HintGap = "FLY THROUGH THE GAP";
        public const string HintScore = "+1 FOR EVERY GATE · AVOID THE BRICKS";
        public const string CompletedToast = "NICE! YOU'RE READY";

        private readonly int _completionScore;
        private float _startY;

        public CoachStep Step { get; private set; } = CoachStep.Inactive;
        public bool IsActive => Step != CoachStep.Inactive && Step != CoachStep.Completed;

        public TutorialCoach(int completionScore)
        {
            _completionScore = completionScore < 1 ? 1 : completionScore;
        }

        /// <summary>Starts coaching for a run. Returns the first hint, or null if the tutorial is already done.</summary>
        public string Begin(bool alreadyCompleted, float playerStartY)
        {
            if (alreadyCompleted)
            {
                Step = CoachStep.Completed;
                return null;
            }

            _startY = playerStartY;
            Step = CoachStep.Climb;
            return HintClimb;
        }

        /// <summary>Per-frame progress check. Returns a new hint when the step changes, otherwise null.</summary>
        public string OnPlayerProgress(float playerY, int jumpCount)
        {
            if (Step == CoachStep.Climb && (playerY - _startY > 1.6f || jumpCount >= 4))
            {
                Step = CoachStep.ThroughGap;
                return HintGap;
            }

            return null;
        }

        /// <summary>Score update. Returns a hint, <see cref="CompletedToast"/> on completion, or null.</summary>
        public string OnScore(int score, out bool completedNow)
        {
            completedNow = false;
            if (!IsActive) return null;

            if (score >= _completionScore)
            {
                Step = CoachStep.Completed;
                completedNow = true;
                return CompletedToast;
            }

            if (score >= 1 && Step != CoachStep.Scoring)
            {
                Step = CoachStep.Scoring;
                return HintScore;
            }

            return null;
        }

        public void Stop()
        {
            if (IsActive) Step = CoachStep.Inactive;
        }
    }
}
