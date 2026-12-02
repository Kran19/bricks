using UnityEngine;

namespace AmazingBricks
{
    /// <summary>
    /// Deterministic autoplay bot for soak tests and profiling builds (never active in normal play).
    /// It follows the guaranteed flight corridor of the current segment using only the public tap API, so it
    /// exercises exactly the same input → physics → scoring path as a human. Restarts runs automatically.
    /// Enable with the <c>-autoplay</c> command-line argument or by calling <see cref="Enable"/>.
    /// </summary>
    public class AutoPilot : MonoBehaviour
    {
        [SerializeField] private GameManager gameManager;
        [SerializeField] private bool autoRestart = true;
        [SerializeField] private float restartDelay = 0.6f;
        [SerializeField] private bool noviceMode;

        private float _nextTapTime;
        private float _restartAt = -1f;
        private int _lastDir = 1;
        private int _tapCounter;

        public bool IsEnabled { get; private set; }
        public int RunsCompleted { get; private set; }
        public int BestScoreSeen { get; private set; }
        public long TotalScore { get; private set; }

        public void Enable(GameManager manager, bool restartAutomatically = true, bool simulateNovice = false)
        {
            gameManager = manager;
            autoRestart = restartAutomatically;
            noviceMode = simulateNovice;
            _tapCounter = 0;
            IsEnabled = true;
        }

        public void Disable() => IsEnabled = false;

        private void Update()
        {
            if (!IsEnabled || gameManager == null || gameManager.StateManager == null) return;
            GameStateManager sm = gameManager.StateManager;

            switch (sm.CurrentState)
            {
                case GameState.MainMenu:
                    gameManager.StartNewRun();
                    break;

                case GameState.Ready:
                    if (gameManager.TutorialController != null)
                    {
                        if (gameManager.TutorialController.IsInstructionsVisible) gameManager.TutorialController.Continue();
                        else
                        {
                            float firstTarget = TargetX(gameManager.PlayerController != null ? gameManager.PlayerController.transform.position.y : -3.2f,
                                out _, out _, out _);
                            gameManager.TutorialController.SimulateDirectionalTap(firstTarget < 0f ? -1 : 1);
                        }
                    }
                    break;

                case GameState.Playing:
                    Steer();
                    break;

                case GameState.GameOver:
                    if (_restartAt < 0f)
                    {
                        RunsCompleted++;
                        int s = gameManager.LastRunSummary.score;
                        TotalScore += s;
                        if (s > BestScoreSeen) BestScoreSeen = s;
                        _restartAt = Time.unscaledTime + restartDelay;
                    }
                    else if (autoRestart && Time.unscaledTime >= _restartAt)
                    {
                        _restartAt = -1f;
                        gameManager.StartNewRun();
                    }
                    break;
            }
        }

        private void Steer()
        {
            PlayerController player = gameManager.PlayerController;
            if (player == null || !player.IsAlive || Time.time < _nextTapTime) return;

            Vector2 pos = player.transform.position;
            Vector2 vel = player.Physics.Velocity;
            float targetX = TargetX(pos.y, out float nextBarBottom, out float gapHalf, out float gapCenter);

            // Below a gate and not lined up with its gap: hold off tapping unless we are about to drop off-screen.
            CameraFollow cam = gameManager.CameraFollow;
            float floor = cam != null ? cam.CameraBottomY + 1.35f : pos.y - 3f;
            bool nearBar = nextBarBottom - pos.y < 1.85f;
            bool aligned = Mathf.Abs(pos.x - gapCenter) < Mathf.Max(0.28f, gapHalf - 0.58f);

            bool shouldTap = vel.y < (noviceMode ? 0.4f : 0.8f) || pos.y < floor;
            if (nearBar && !aligned && pos.y > floor) shouldTap = vel.y < -3.8f || (nextBarBottom - pos.y > 1.35f && vel.y < -2.0f);
            if (!shouldTap) return;

            // Always steer into the corridor / gap centre (never away into a bar edge).
            float wobble = noviceMode ? Mathf.Sin(_tapCounter * 1.7f) * 0.14f : 0f;
            float aimX = nearBar ? gapCenter : (targetX + wobble);
            float dx = aimX - pos.x;
            int dir = Mathf.Abs(dx) < 0.06f ? -_lastDir : (dx < 0f ? -1 : 1);
            _lastDir = dir;
            _tapCounter++;
            player.TriggerJump(dir);
            _nextTapTime = Time.time + (noviceMode ? 0.20f : 0.12f);
        }

        private float TargetX(float y, out float nextBarBottom, out float gapHalf, out float gapCenter)
        {
            nextBarBottom = float.MaxValue;
            gapHalf = 1f;
            gapCenter = 0f;
            ObstacleManager om = gameManager.ObstacleManager;
            if (om == null || om.ActiveGateCount == 0) return 0f;

            // Keep targeting the gate directly ahead until the player has fully cleared its bar top.
            ObstacleGate below = null;
            ObstacleGate above = null;
            for (int i = 0; i < om.ActiveGateCount; i++)
            {
                ObstacleGate g = om.ActiveGates[i];
                if (g == null || !g.gameObject.activeSelf) continue;
                float clearY = g.WorldY + g.Layout.barHeight * 0.5f + 0.24f;
                if (clearY <= y && (below == null || g.WorldY > below.WorldY)) below = g;
                if (clearY > y && (above == null || g.WorldY < above.WorldY)) above = g;
            }

            if (above != null)
            {
                GateLayout a = above.Layout;
                nextBarBottom = a.worldY - a.barHeight * 0.5f;
                gapHalf = a.gapWidth * 0.5f;
                gapCenter = a.gapCenterX;
            }

            if (below == null) return above != null ? above.Layout.gapCenterX : 0f;
            GateLayout l = below.Layout;
            if (above != null && above != below)
            {
                // Follow the validated diagonal flight corridor cleanly between staggered squares toward the next gate.
                float span = Mathf.Max(0.01f, above.WorldY - below.WorldY);
                float t = Mathf.Clamp01((y + 0.55f - below.WorldY) / span);
                return Mathf.Lerp(l.gapCenterX, above.Layout.gapCenterX, t);
            }
            return ObstaclePatternGenerator.PathX(l, y - l.worldY);
        }

        /// <summary>Attaches an autoplay bot when the player is launched with <c>-autoplay</c>.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapFromCommandLine()
        {
            if (!HasArg("-autoplay")) return;
            GameManager gm = Object.FindFirstObjectByType<GameManager>();
            if (gm == null) return;
            AutoPilot bot = gm.gameObject.AddComponent<AutoPilot>();
            bot.Enable(gm);

            PerformanceProbe probe = gm.gameObject.AddComponent<PerformanceProbe>();
            float seconds = 120f;
            string s = GetArg("-soakSeconds");
            if (!string.IsNullOrEmpty(s)) float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out seconds);
            probe.Begin(gm, bot, seconds, GetArg("-perfReport"), true);
        }

        public static bool HasArg(string name)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++) if (args[i] == name) return true;
            return false;
        }

        public static string GetArg(string name)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
