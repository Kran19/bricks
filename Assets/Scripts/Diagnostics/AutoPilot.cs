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
                            float firstTarget = TargetX(
                                gameManager.PlayerController != null ? gameManager.PlayerController.transform.position.y : -3.2f,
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
            JumpKinematics kin = player.Physics.Kinematics;
            CameraFollow cam = gameManager.CameraFollow;
            float floor = cam != null ? cam.CameraBottomY + 1.35f : pos.y - 3f;
            float targetX = TargetX(pos.y, out float nextBarBottom, out _, out float gapCenter);

            bool nearBar = nextBarBottom - pos.y < 1.35f;
            float wobble = noviceMode ? Mathf.Sin(_tapCounter * 1.7f) * 0.12f : 0f;
            float aimX = nearBar ? gapCenter : (targetX + wobble);

            // Simulate exact JumpKinematics arcs for waiting, tapping left, and tapping right.
            float tapHorizon = Mathf.Clamp(kin.TimeToApex * 1.15f, 0.26f, 0.42f);
            float waitHorizon = noviceMode ? 0.20f : 0.16f;
            const float pad = 0.29f;

            float waitSurvive = SimulateArc(pos, vel, kin, floor, waitHorizon, pad, out _, out _);
            bool waitSafe = waitSurvive >= waitHorizon - 0.001f;

            Vector2 leftVel = new Vector2(-kin.horizontalSpeed, kin.verticalSpeed);
            Vector2 rightVel = new Vector2(kin.horizontalSpeed, kin.verticalSpeed);
            float leftSurvive = SimulateArc(pos, leftVel, kin, floor, tapHorizon, pad, out float leftEndX, out _);
            float rightSurvive = SimulateArc(pos, rightVel, kin, floor, tapHorizon, pad, out float rightEndX, out _);
            bool leftSafe = leftSurvive >= tapHorizon - 0.001f;
            bool rightSafe = rightSurvive >= tapHorizon - 0.001f;

            bool wantsClimb = vel.y < (noviceMode ? 0.6f : 1.2f) || pos.y < floor + 0.35f;
            if (!waitSafe)
            {
                // Coasting would hit a brick or drop out: pick the safest escape tap immediately.
                int escapeDir = ChooseDirection(leftSafe, rightSafe, leftSurvive, rightSurvive, leftEndX, rightEndX, aimX);
                ExecuteTap(player, escapeDir);
                return;
            }

            if (!wantsClimb) return;
            if (!leftSafe && !rightSafe) return; // Right under a brick ceiling: let gravity drop slightly before jumping.

            int dir = ChooseDirection(leftSafe, rightSafe, leftSurvive, rightSurvive, leftEndX, rightEndX, aimX);
            ExecuteTap(player, dir);
        }

        private void ExecuteTap(PlayerController player, int dir)
        {
            _tapCounter++;
            player.TriggerJump(dir);
            _nextTapTime = Time.time + (noviceMode ? 0.20f : 0.12f);
        }

        private static int ChooseDirection(
            bool leftSafe, bool rightSafe,
            float leftSurvive, float rightSurvive,
            float leftEndX, float rightEndX,
            float aimX)
        {
            if (leftSafe && !rightSafe) return -1;
            if (rightSafe && !leftSafe) return 1;
            if (!leftSafe && !rightSafe) return leftSurvive >= rightSurvive ? -1 : 1;
            return Mathf.Abs(leftEndX - aimX) <= Mathf.Abs(rightEndX - aimX) ? -1 : 1;
        }

        /// <summary>
        /// Zero-allocation kinematic arc lookahead against all active gates and small squares.
        /// Returns collision-free survival duration in [0, horizon].
        /// </summary>
        private float SimulateArc(
            Vector2 startPos,
            Vector2 startVel,
            JumpKinematics kin,
            float floorY,
            float horizon,
            float pad,
            out float endX,
            out float endY)
        {
            ObstacleManager om = gameManager.ObstacleManager;
            float x = startPos.x;
            float y = startPos.y;
            float vx = startVel.x;
            float vy = startVel.y;
            const float dt = 0.025f;
            float t = 0f;

            float halfWidth = 2.8125f;
            if (om != null && om.ActiveGateCount > 0 && om.ActiveGates[0] != null)
            {
                halfWidth = Mathf.Max(1.5f, om.ActiveGates[0].Layout.playfieldHalfWidth);
            }
            float wallLimit = halfWidth - 0.26f;

            while (t < horizon)
            {
                float step = Mathf.Min(dt, horizon - t);
                vy = Mathf.Max(vy - kin.gravity * step, -kin.maxFallSpeed);
                x = Mathf.Clamp(x + vx * step, -wallLimit, wallLimit);
                y += vy * step;

                if (y < floorY - 0.65f || HitsAnyActiveGate(om, x, y, pad))
                {
                    endX = x;
                    endY = y;
                    return t;
                }

                t += step;
            }

            endX = x;
            endY = y;
            return horizon;
        }

        private static bool HitsAnyActiveGate(ObstacleManager om, float px, float py, float pad)
        {
            if (om == null) return false;
            int count = om.ActiveGateCount;
            for (int i = 0; i < count; i++)
            {
                ObstacleGate g = om.ActiveGates[i];
                if (g == null || !g.gameObject.activeSelf) continue;
                GateLayout l = g.Layout;

                // Quick vertical reject across the gate's bars and segment small bricks.
                float segMinY = l.worldY - 1.2f;
                float segMaxY = l.worldY + Mathf.Max(l.segmentHeight, 4.8f) + 0.8f;
                if (py < segMinY || py > segMaxY) continue;

                float drift = Mathf.Abs(l.barDriftAmplitude);
                float leftInner = l.gapCenterX - l.gapWidth * 0.5f + drift;
                float rightInner = l.gapCenterX + l.gapWidth * 0.5f - drift;

                // Left horizontal bar
                if (!l.hideLeftBar)
                {
                    float barY = l.worldY + l.leftBarOffsetY;
                    float halfH = l.EffectiveLeftBarHeight * 0.5f + pad;
                    if (Mathf.Abs(py - barY) < halfH && px < leftInner + pad) return true;
                }

                // Right horizontal bar
                if (!l.hideRightBar)
                {
                    float barY = l.worldY + l.rightBarOffsetY;
                    float halfH = l.EffectiveRightBarHeight * 0.5f + pad;
                    if (Mathf.Abs(py - barY) < halfH && px > rightInner - pad) return true;
                }

                // Optional center horizontal bar
                if (l.hasCenterBar)
                {
                    float barY = l.worldY + l.centerBarOffsetY;
                    float halfH = l.EffectiveCenterBarHeight * 0.5f + pad;
                    float halfW = l.centerBarWidth * 0.5f + drift + pad;
                    if (Mathf.Abs(py - barY) < halfH && Mathf.Abs(px - l.centerBarX) < halfW) return true;
                }

                // Active small squares inside this segment
                if (HitsSmallBrick(px, py, l.worldY, l.smallBrickLower, pad)) return true;
                if (HitsSmallBrick(px, py, l.worldY, l.smallBrickUpper, pad)) return true;
            }
            return false;
        }

        private static bool HitsSmallBrick(float px, float py, float gateWorldY, SmallBrickLayout brick, float pad)
        {
            if (!brick.active) return false;
            float by = gateWorldY + brick.localPosition.y;
            float half = brick.EffectiveHalfExtent + pad;
            if (Mathf.Abs(py - by) >= half) return false;

            float halfX = half + Mathf.Abs(brick.driftAmplitude);
            return Mathf.Abs(px - brick.localPosition.x) < halfX;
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
                float clearY = g.WorldY + g.Layout.MaxBarTopOffset + 0.24f;
                if (clearY <= y && (below == null || g.WorldY > below.WorldY)) below = g;
                if (clearY > y && (above == null || g.WorldY < above.WorldY)) above = g;
            }

            if (above != null)
            {
                GateLayout a = above.Layout;
                nextBarBottom = a.worldY + a.MinBarBottomOffset;
                gapHalf = a.gapWidth * 0.5f;
                gapCenter = a.gapCenterX;
            }

            if (below == null) return above != null ? above.Layout.gapCenterX : 0f;
            GateLayout l = below.Layout;
            if (above != null && above != below)
            {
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
