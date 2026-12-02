using System.Collections;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AmazingBricks.Tests.PlayMode
{
    /// <summary>
    /// End-to-end tests against the real AmazingBricks scene: input, physics, collision, scoring, difficulty,
    /// pause/resume, restart, lifecycle, persistence across an app restart, every UI button, and a soak run.
    /// Every test uses an isolated save file (never touches real player data).
    /// </summary>
    public class AmazingBricksPlayModeTests
    {
        private const string MainSceneName = "AmazingBricks";
        private string _savePath;
        private InputTestFixture _inputFixture;

        [SetUp]
        public void SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, $"ab_play_{System.Guid.NewGuid():N}.json");
            SaveManager.TestPathOverride = _savePath;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (_inputFixture != null) { _inputFixture.TearDown(); _inputFixture = null; }
            SaveManager.TestPathOverride = null;
            foreach (string p in new[] { _savePath, _savePath + ".bak", _savePath + ".tmp" })
            {
                if (File.Exists(p)) File.Delete(p);
            }
        }

        // ------------------------------------------------------------------ helpers

        private static IEnumerator LoadGame(System.Action<GameManager> onLoaded)
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(MainSceneName, LoadSceneMode.Single);
            Assert.IsNotNull(op, "Main scene must be in Build Settings.");
            while (!op.isDone) yield return null;

            GameManager gm = null;
            for (int i = 0; i < 30 && (gm == null || gm.StateManager == null || !gm.StateManager.IsMainMenu); i++)
            {
                gm = Object.FindFirstObjectByType<GameManager>();
                yield return null;
            }

            Assert.IsNotNull(gm, "GameManager must exist.");
            Assert.AreEqual(GameState.MainMenu, gm.StateManager.CurrentState, "Loading must end in MainMenu.");
            onLoaded(gm);
        }

        private static Button FindButton(Component root, string name)
        {
            foreach (Button b in root.GetComponentsInChildren<Button>(true))
            {
                if (b.name == name) return b;
            }

            Assert.Fail($"Button '{name}' not found under {root.name}");
            return null;
        }

        private static void Click(Component root, string name)
        {
            Button b = FindButton(root, name);
            Assert.IsTrue(b.gameObject.activeInHierarchy, $"Button '{name}' is not visible");
            Assert.IsTrue(b.interactable, $"Button '{name}' is not interactable");
            b.onClick.Invoke();
        }

        /// <summary>From MainMenu to an active run (skips HOW TO PLAY via CONTINUE, then first tap right).</summary>
        private static IEnumerator StartPlaying(GameManager gm)
        {
            Click(gm.MainMenuController, "PlayButton");
            yield return null;
            Assert.AreEqual(GameState.Ready, gm.StateManager.CurrentState);
            if (gm.TutorialController.IsInstructionsVisible)
            {
                Click(gm.TutorialController, "ContinueButton");
                yield return null;
            }

            Assert.IsTrue(gm.TutorialController.IsReadyVisible);
            gm.TutorialController.SimulateDirectionalTap(1);
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.AreEqual(GameState.Playing, gm.StateManager.CurrentState);
        }

        /// <summary>Moves the player into the gate's score trigger so scoring happens through physics.</summary>
        private static IEnumerator FlyThroughGate(GameManager gm, ObstacleGate gate)
        {
            Assert.IsNotNull(gate, "Expected an unscored gate to fly through.");
            GateLayout l = gate.Layout;
            Vector2 target = new Vector2(l.gapCenterX, gate.WorldY + l.barHeight * 0.5f + 0.12f);
            Rigidbody2D rb = gm.PlayerController.Physics.Body;
            // Sync transform alongside interpolated Rigidbody2D so the fall-out check never sees a stale position.
            gm.PlayerController.transform.position = new Vector3(target.x, target.y, 0f);
            rb.position = target;
            rb.linearVelocity = new Vector2(0f, 6f);
            Physics2D.SyncTransforms();
            if (gm.CameraFollow != null)
            {
                Vector3 c = gm.CameraFollow.transform.position;
                c.y = Mathf.Max(c.y, gate.WorldY + 1.4f);
                gm.CameraFollow.transform.position = c;
            }

            gm.ObstacleManager.EnsureGatesSpawnedAhead();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
        }

        private static ObstacleGate LowestUnscoredGate(GameManager gm)
        {
            ObstacleGate best = null;
            foreach (ObstacleGate g in gm.ObstacleManager.ActiveGates)
            {
                if (g != null && !g.HasBeenScored && (best == null || g.WorldY < best.WorldY)) best = g;
            }

            return best;
        }

        // ------------------------------------------------------------------ tests

        [UnityTest]
        public IEnumerator Flow_MenuHowToPlayPlayPauseResumeScoreGameOverRestartHome()
        {
            GameManager gm = null;
            yield return LoadGame(g => gm = g);

            Assert.IsTrue(gm.MainMenuController.IsVisible);
            Assert.IsFalse(gm.GameplayHudController.IsVisible);

            // First launch: HOW TO PLAY shows, CONTINUE moves to the TAP cue.
            Click(gm.MainMenuController, "PlayButton");
            yield return null;
            Assert.AreEqual(GameState.Ready, gm.StateManager.CurrentState);
            Assert.IsTrue(gm.TutorialController.IsInstructionsVisible);
            Assert.IsFalse(gm.PlayerController.Physics.IsSimulated, "Player waits in Ready.");
            Click(gm.TutorialController, "ContinueButton");
            yield return null;
            Assert.IsTrue(gm.TutorialController.IsReadyVisible);
            Assert.IsTrue(gm.SaveManager.HowToPlaySeen);

            gm.TutorialController.SimulateDirectionalTap(1);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(GameState.Playing, gm.StateManager.CurrentState);
            Assert.Greater(gm.PlayerController.Physics.Velocity.x, 0f);
            Assert.Greater(gm.ObstacleManager.ActiveGateCount, 0, "Obstacles spawn when play starts.");
            Assert.IsNotNull(gm.GameplayHudController.CurrentHint, "First-play coaching hint is shown.");

            // Pause via the HUD button freezes the simulation.
            Click(gm.GameplayHudController, "PauseButton");
            yield return null;
            Assert.AreEqual(GameState.Paused, gm.StateManager.CurrentState);
            Assert.AreEqual(0f, Time.timeScale);
            Vector3 frozen = gm.PlayerController.transform.position;
            for (int i = 0; i < 10; i++) yield return null;
            Assert.AreEqual(frozen, gm.PlayerController.transform.position, "Nothing moves while paused.");

            Click(gm.PauseMenuController, "ResumeButton");
            yield return null;
            Assert.AreEqual(GameState.Playing, gm.StateManager.CurrentState);
            Assert.AreEqual(1f, Time.timeScale);

            // Score through physics (score trigger), exactly once per gate.
            ObstacleGate gate = LowestUnscoredGate(gm);
            yield return FlyThroughGate(gm, gate);
            Assert.AreEqual(1, gm.ScoreManager.CurrentScore);
            Assert.IsTrue(gate.HasBeenScored);
            yield return FlyThroughGate(gm, gate);
            Assert.AreEqual(1, gm.ScoreManager.CurrentScore, "Re-entering a gate never scores again.");
            Assert.AreEqual("1", FindScoreText(gm), "HUD shows the live score.");

            // Collision -> game over.
            yield return Crash(gm);
            Assert.AreEqual(GameState.GameOver, gm.StateManager.CurrentState);
            Assert.IsTrue(gm.GameOverController.IsVisible);
            Assert.AreEqual(1, gm.LastRunSummary.score);

            // PLAY AGAIN -> clean Ready (HOW TO PLAY not shown again).
            Click(gm.GameOverController, "PlayAgainButton");
            yield return null;
            Assert.AreEqual(GameState.Ready, gm.StateManager.CurrentState);
            Assert.IsFalse(gm.TutorialController.IsInstructionsVisible, "Experienced players skip HOW TO PLAY.");
            Assert.AreEqual(0, gm.ScoreManager.CurrentScore);

            // Home.
            gm.TutorialController.SimulateDirectionalTap(-1);
            yield return null;
            Click(gm.GameplayHudController, "PauseButton");
            yield return null;
            Click(gm.PauseMenuController, "HomeButton");
            yield return null;
            Assert.AreEqual(GameState.MainMenu, gm.StateManager.CurrentState);
            Assert.IsTrue(gm.MainMenuController.IsVisible);
            Assert.AreEqual(1f, Time.timeScale);
        }

        private static string FindScoreText(GameManager gm)
        {
            foreach (TMP_Text t in gm.GameplayHudController.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t.name == "Score") return t.text;
            }

            return null;
        }

        private static IEnumerator Crash(GameManager gm)
        {
            GameObject hazard = new GameObject("TestHazard");
            hazard.transform.position = gm.PlayerController.transform.position + new Vector3(0f, 0.6f, 0f);
            BoxCollider2D col = hazard.AddComponent<BoxCollider2D>();
            col.size = new Vector2(3f, 0.6f);
            hazard.AddComponent<ObstacleHazard>();
            gm.PlayerController.TriggerJump(1);
            float timeout = 2f;
            while (gm.StateManager.CurrentState != GameState.GameOver && timeout > 0f)
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }

            Object.Destroy(hazard);
        }

        [UnityTest]
        public IEnumerator Input_KeyboardAndTouchDriveDirectionalJumpsWithDebounce()
        {
            // InputTestFixture installs InputTestRuntime so virtual keyboard/touch events work even in -batchmode.
            _inputFixture = new InputTestFixture();
            _inputFixture.Setup();
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            Touchscreen touch = InputSystem.AddDevice<Touchscreen>();

            GameManager gm = null;
            yield return LoadGame(g => gm = g);
            gm.SaveManager.SetHowToPlaySeen(true);
            yield return StartPlaying(gm);
            // Open-air input test: remove obstacles so repeated test jumps don't collide with gate 0 mid-test.
            gm.ObstacleManager.SetSpawningActive(false);
            gm.ObstacleManager.ClearActiveGates();

            yield return new WaitForSecondsRealtime(0.1f);
            int jumps = gm.PlayerController.JumpCount;
            _inputFixture.Press(keyboard.leftArrowKey, queueEventOnly: true);
            yield return null;
            Assert.AreEqual(jumps + 1, gm.PlayerController.JumpCount, "Left arrow = one jump.");
            _inputFixture.Release(keyboard.leftArrowKey, queueEventOnly: true);
            yield return new WaitForFixedUpdate();
            Assert.Less(gm.PlayerController.Physics.Velocity.x, 0f);

            yield return new WaitForSecondsRealtime(0.1f);
            Vector2 rightSide = new Vector2(Screen.width * 0.8f, Screen.height * 0.45f);
            // queueEventOnly: true lets the next frame's InputSystem.Update() deliver Began right before PlayerController.Update().
            _inputFixture.BeginTouch(1, rightSide, queueEventOnly: true, screen: touch);
            yield return null;
            Assert.AreEqual(jumps + 2, gm.PlayerController.JumpCount, "Right-half tap = one jump.");
            _inputFixture.EndTouch(1, rightSide, queueEventOnly: true, screen: touch);
            yield return new WaitForFixedUpdate();
            Assert.Greater(gm.PlayerController.Physics.Velocity.x, 0f);

            // Holding a key never repeats; only new presses jump.
            yield return new WaitForSecondsRealtime(0.1f);
            _inputFixture.Press(keyboard.rightArrowKey, queueEventOnly: true);
            for (int i = 0; i < 6; i++) yield return null;
            _inputFixture.Release(keyboard.rightArrowKey, queueEventOnly: true);
            yield return null;
            Assert.AreEqual(jumps + 3, gm.PlayerController.JumpCount, "A held key produces exactly one jump.");

            // Two presses on consecutive frames (~16 ms apart < 45 ms debounce) produce one jump + one rejection.
            yield return new WaitForSecondsRealtime(0.1f);
            int beforeJumps = gm.PlayerController.JumpCount;
            int beforeRejected = gm.PlayerController.RejectedInputCount;
            _inputFixture.Press(keyboard.leftArrowKey, queueEventOnly: true);
            yield return null;
            _inputFixture.Release(keyboard.leftArrowKey); // immediate release so the very next frame sees a fresh press
            _inputFixture.Press(keyboard.leftArrowKey, queueEventOnly: true);
            yield return null;
            _inputFixture.Release(keyboard.leftArrowKey, queueEventOnly: true);
            yield return null;
            Assert.AreEqual(beforeJumps + 1, gm.PlayerController.JumpCount, "Second press inside debounce window must not jump.");
            Assert.GreaterOrEqual(gm.PlayerController.RejectedInputCount, beforeRejected + 1, "Debounce filter must count the rejected bounce.");
        }

        [UnityTest]
        public IEnumerator Collision_TriggersGameOverExactlyOnce()
        {
            GameManager gm = null;
            yield return LoadGame(g => gm = g);
            gm.SaveManager.SetHowToPlaySeen(true);
            yield return StartPlaying(gm);

            int overBefore = gm.StateManager.GameOverCount;
            yield return Crash(gm);
            Assert.AreEqual(GameState.GameOver, gm.StateManager.CurrentState);

            // Further hits, repeated calls and death events are all ignored.
            gm.TriggerGameOver();
            gm.TriggerGameOver();
            gm.PauseGame();
            gm.ResumeGame();
            for (int i = 0; i < 5; i++) yield return new WaitForFixedUpdate();
            Assert.AreEqual(overBefore + 1, gm.StateManager.GameOverCount);
            Assert.IsFalse(gm.PlayerController.IsAlive);
            Assert.IsFalse(gm.PlayerController.Physics.IsSimulated);
        }

        [UnityTest]
        public IEnumerator Restart_StartsACleanSessionAndResetsDifficulty()
        {
            GameManager gm = null;
            yield return LoadGame(g => gm = g);
            gm.SaveManager.SetHowToPlaySeen(true);
            yield return StartPlaying(gm);

            for (int i = 0; i < 3; i++) yield return FlyThroughGate(gm, LowestUnscoredGate(gm));
            gm.DifficultyManager.UpdateDifficultyForScore(150);
            gm.PlayerController.Physics.SetSpeedMultiplier(gm.DifficultyManager.SpeedMultiplier);
            Assert.AreEqual(DifficultyStage.Master, gm.DifficultyManager.CurrentStage);

            Click(gm.GameplayHudController, "PauseButton");
            yield return null;
            Click(gm.PauseMenuController, "RestartButton");
            yield return null;

            Assert.AreEqual(GameState.Ready, gm.StateManager.CurrentState);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(0, gm.ScoreManager.CurrentScore);
            Assert.AreEqual("0", FindScoreText(gm));
            Assert.AreEqual(DifficultyStage.Beginner, gm.DifficultyManager.CurrentStage);
            Assert.AreEqual(gm.DifficultyManager.Evaluate(0).speedMultiplier, gm.PlayerController.Physics.SpeedMultiplier, 1e-4f);
            Assert.Greater(gm.ObstacleManager.ActiveGateCount, 0, "Obstacles are immediately visible at Score 0 in Ready (no empty start).");
            Assert.AreEqual(gm.Config.firstGateY, LowestUnscoredGate(gm).WorldY, 1e-3f, "First gate sits visible at firstGateY in Ready.");
            Assert.AreEqual(gm.Config.playerStartPosition.x, gm.PlayerController.transform.position.x, 1e-4f);
            Assert.AreEqual(gm.Config.playerStartPosition.y, gm.PlayerController.transform.position.y, 1e-4f);
            Assert.AreEqual(0f, gm.CameraFollow.transform.position.y, 1e-4f);
            Assert.IsTrue(gm.PlayerController.IsAlive);
            Assert.IsFalse(gm.PauseMenuController.IsVisible);

            gm.TutorialController.SimulateDirectionalTap(1);
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(GameState.Playing, gm.StateManager.CurrentState);
            Assert.AreEqual(gm.Config.firstGateY, LowestUnscoredGate(gm).WorldY, 1e-3f, "Visible Score-0 gate stays seamlessly in place when play begins.");
        }

        [UnityTest]
        public IEnumerator Difficulty_TransitionGivesFeedbackAndSpeedsUpPlayer()
        {
            GameManager gm = null;
            yield return LoadGame(g => gm = g);
            gm.SaveManager.SetHowToPlaySeen(true);
            gm.SaveManager.SetTutorialCompleted(true);
            yield return StartPlaying(gm);

            float startSpeed = gm.PlayerController.Physics.SpeedMultiplier;
            Assert.AreEqual(DifficultyTier.VeryEasy, gm.DifficultyManager.CurrentTier);

            // Pass 21 obstacles -> crosses into Normal (Score 21–40, Moving Bricks & Varied Heights unlocked) with toast & faster tempo.
            for (int i = 0; i < 21; i++)
            {
                ObstacleGate g = LowestUnscoredGate(gm);
                yield return FlyThroughGate(gm, g);
                if (gm.StateManager.CurrentState != GameState.Playing) break;
            }

            Assert.AreEqual(21, gm.ScoreManager.CurrentScore);
            Assert.AreEqual(DifficultyTier.Normal, gm.DifficultyManager.CurrentTier);
            StringAssert.Contains("MOVING BRICKS", gm.GameplayHudController.LastToast);
            Assert.Greater(gm.PlayerController.Physics.SpeedMultiplier, startSpeed);

            // Game Over freezes gameplay & records total obstacles passed + best band reached.
            yield return Crash(gm);
            Assert.AreEqual(GameState.GameOver, gm.StateManager.CurrentState);
            Assert.GreaterOrEqual(gm.SaveManager.TotalObstaclesPassed, 21);
            Assert.AreEqual(DifficultyTier.Normal, gm.SaveManager.BestTierReached);
        }

        [UnityTest]
        public IEnumerator Mechanics_DisappearingAndRotatingBricksBehaveAndResetCleanly()
        {
            GameObject go = new GameObject("MechanicBrick");
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            BoxCollider2D col = go.AddComponent<BoxCollider2D>();
            ObstacleMovement mv = go.AddComponent<ObstacleMovement>();
            try
            {
                mv.ConfigureBehaviors(Vector3.zero, 0.5f, 0.3f, 0f, -1f, 1f,
                    blinkPeriod: 1.0f, blinkDutyCycle: 0.5f, blinkPhase: 0f, rotationSpeedDeg: 90f, dynamicTiming: true);
                Assert.IsTrue(mv.IsMoving);
                Assert.IsTrue(mv.IsDisappearing);
                Assert.IsTrue(mv.IsRotating);

                bool sawSolid = false;
                bool sawVanished = false;
                float elapsed = 0f;
                while (elapsed < 1.2f)
                {
                    if (col.enabled) sawSolid = true;
                    else sawVanished = true;
                    elapsed += Time.deltaTime;
                    yield return null;
                }

                Assert.IsTrue(sawSolid && sawVanished, "Disappearing brick toggles cleanly between solid and ghosted.");
                Assert.AreNotEqual(Quaternion.identity, go.transform.localRotation, "Rotating brick turns smoothly.");

                mv.FreezeInPlace();
                Assert.IsFalse(mv.IsMoving, "FreezeInPlace stops obstacle movement on collision.");
                Assert.IsFalse(mv.IsRotating, "FreezeInPlace stops obstacle rotation on collision.");
                Assert.IsFalse(mv.IsDisappearing, "FreezeInPlace stops blinking on collision.");

                mv.StopAndReset();
                Assert.IsTrue(col.enabled, "Pooled brick restores solid collider on reset.");
                Assert.AreEqual(Quaternion.identity, go.transform.localRotation, "Pooled brick restores upright angle.");
                Assert.AreEqual(1f, sr.color.a, 0.001f, "Pooled brick restores full opacity.");
            }
            finally
            {
                Object.Destroy(go);
            }
        }

        [UnityTest]
        public IEnumerator Balancing_NovicePlayerSurvivesLevel1Easily()
        {
            GameManager gm = null;
            yield return LoadGame(g => gm = g);
            gm.SaveManager.SetHowToPlaySeen(true);
            gm.SaveManager.SetTutorialCompleted(true);
            gm.SetObstacleSeedForTesting(42);

            AutoPilot novice = gm.gameObject.AddComponent<AutoPilot>();
            // Slow casual taps (0.24s) with aim wobble simulate a genuine first-time player.
            novice.Enable(gm, restartAutomatically: false, simulateNovice: true);

            int targetScore = 11; // clear Score 0–10 Easy band (all 11 unique opening patterns) into Score 11+ Easy-to-Normal
            float elapsed = 0f;
            while (elapsed < 35f && gm.ScoreManager.CurrentScore < targetScore && !gm.StateManager.IsGameOver)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            novice.Disable();
            ObstacleGate hitGate = LowestUnscoredGate(gm);
            string gateInfo = hitGate != null
                ? $"gate={hitGate.Layout.gateIndex} ({hitGate.Layout.arrangementName}) y={hitGate.WorldY:F2} gap={hitGate.Layout.gapCenterX:F2} w={hitGate.Layout.gapWidth:F2} hideL={hitGate.Layout.hideLeftBar} hideR={hitGate.Layout.hideRightBar} cBar={hitGate.Layout.hasCenterBar}@{hitGate.Layout.centerBarX:F2}"
                : "none";
            Assert.IsFalse(gm.StateManager.IsGameOver,
                $"Novice died too early at score {gm.ScoreManager.CurrentScore} (cause={gm.PlayerController.LastDeathCause}, player={gm.PlayerController.transform.position}, impact={gm.PlayerController.Physics.LastImpactPoint}, {gateInfo}).");
            Assert.GreaterOrEqual(gm.ScoreManager.CurrentScore, targetScore, "Novice must comfortably clear Score 0–10 Easy band.");
            Assert.AreEqual(DifficultyTier.Easy, gm.DifficultyManager.CurrentTier, "Novice should reach Easy-to-Normal band smoothly.");
        }

        [UnityTest]
        public IEnumerator Collision_RecordsDeathCauseClearly()
        {
            GameManager gm = null;
            yield return LoadGame(g => gm = g);
            gm.SaveManager.SetHowToPlaySeen(true);
            yield return StartPlaying(gm);

            yield return Crash(gm);
            Assert.AreEqual(GameState.GameOver, gm.StateManager.CurrentState);
            Assert.AreEqual(DeathCause.HitGateBar, gm.PlayerController.LastDeathCause, "Collision with a hazard records exact cause.");
        }

        [UnityTest]
        public IEnumerator Lifecycle_AppInterruptionPausesRunAndFlushesBestScore()
        {
            GameManager gm = null;
            yield return LoadGame(g => gm = g);
            gm.SaveManager.SetHowToPlaySeen(true);
            yield return StartPlaying(gm);
            yield return FlyThroughGate(gm, LowestUnscoredGate(gm));
            Assert.AreEqual(0, gm.SaveManager.BestScore, "Best not written mid-run.");

            gm.HandleApplicationPause(true); // incoming call / app switch
            yield return null;
            Assert.AreEqual(GameState.Paused, gm.StateManager.CurrentState);
            Assert.AreEqual(0f, Time.timeScale);
            Assert.AreEqual(1, gm.SaveManager.BestScore, "Best flushed to disk on interruption.");

            gm.HandleApplicationPause(false);
            yield return null;
            Assert.AreEqual(GameState.Paused, gm.StateManager.CurrentState, "Returning never auto-resumes.");
            gm.ResumeGame();
            Assert.AreEqual(GameState.Playing, gm.StateManager.CurrentState);

            gm.EnterMainMenu();
            gm.HandleApplicationPause(true);
            Assert.AreEqual(GameState.MainMenu, gm.StateManager.CurrentState, "Menu is unaffected by interruptions.");
        }

        [UnityTest]
        public IEnumerator Persistence_BestScoreSurvivesApplicationRestart()
        {
            GameManager gm = null;
            yield return LoadGame(g => gm = g);
            gm.SaveManager.SetHowToPlaySeen(true);
            yield return StartPlaying(gm);
            for (int i = 0; i < 4; i++) yield return FlyThroughGate(gm, LowestUnscoredGate(gm));
            yield return Crash(gm);
            Assert.AreEqual(GameState.GameOver, gm.StateManager.CurrentState);
            int best = gm.ScoreManager.BestScore;
            Assert.GreaterOrEqual(best, 4);

            // "Restart the application": reload the scene; all objects (incl. SaveManager) are recreated.
            GameManager gm2 = null;
            yield return LoadGame(g => gm2 = g);
            Assert.AreNotSame(gm, gm2);
            Assert.AreEqual("file", gm2.SaveManager.LoadSource);
            Assert.AreEqual(best, gm2.SaveManager.BestScore);
            Assert.AreEqual(best, gm2.ScoreManager.BestScore);
            bool shown = false;
            foreach (TMP_Text t in gm2.MainMenuController.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t.name == "Value" && t.text == best.ToString()) shown = true;
            }

            Assert.IsTrue(shown, "Main menu shows the persisted best score.");
        }

        [UnityTest]
        public IEnumerator UI_EveryButtonWorks()
        {
            GameManager gm = null;
            yield return LoadGame(g => gm = g);
            string savedUrl = gm.Config.androidStoreUrl;
            string savedIosUrl = gm.Config.iosStoreUrl;
            try
            {
                // Main menu: sound / music toggles.
                bool sound = gm.AudioManager.SoundEnabled;
                Click(gm.MainMenuController, "SoundToggle");
                Assert.AreEqual(!sound, gm.AudioManager.SoundEnabled);
                Click(gm.MainMenuController, "SoundToggle");
                bool music = gm.AudioManager.MusicEnabled;
                Click(gm.MainMenuController, "MusicToggle");
                Assert.AreEqual(!music, gm.AudioManager.MusicEnabled);
                Click(gm.MainMenuController, "MusicToggle");

                // Rate (URL blanked so the test never opens a browser) and Share.
                gm.Config.androidStoreUrl = string.Empty;
                gm.Config.iosStoreUrl = string.Empty;
                Assert.DoesNotThrow(() => Click(gm.MainMenuController, "RateButton"));
                Assert.DoesNotThrow(() => Click(gm.MainMenuController, "ShareButton"));

                // Settings: open, toggles, close, scrim close, HOW TO PLAY.
                Click(gm.MainMenuController, "SettingsButton");
                yield return null;
                Assert.IsTrue(gm.SettingsController.IsVisible);
                bool haptics = gm.HapticsManager.Enabled;
                Click(gm.SettingsController, "HapticsToggle");
                Assert.AreEqual(!haptics, gm.HapticsManager.Enabled);
                Assert.AreEqual(!haptics, gm.SaveManager.HapticsEnabled);
                Click(gm.SettingsController, "SoundToggle");
                Click(gm.SettingsController, "SoundToggle");
                Click(gm.SettingsController, "MusicToggle");
                Click(gm.SettingsController, "MusicToggle");
                Click(gm.SettingsController, "CloseButton");
                yield return null;
                Assert.IsFalse(gm.SettingsController.IsVisible);
                Click(gm.MainMenuController, "SettingsButton");
                yield return null;
                Click(gm.SettingsController, "Scrim");
                yield return null;
                Assert.IsFalse(gm.SettingsController.IsVisible, "Tapping outside closes settings.");
                Click(gm.MainMenuController, "SettingsButton");
                yield return null;
                Click(gm.SettingsController, "HowToPlayButton");
                yield return null;
                Assert.AreEqual(GameState.Ready, gm.StateManager.CurrentState);
                Assert.IsTrue(gm.TutorialController.IsInstructionsVisible);

                // HOW TO PLAY -> CONTINUE -> tap -> HUD pause -> pause menu buttons.
                Click(gm.TutorialController, "ContinueButton");
                yield return null;
                gm.TutorialController.SimulateDirectionalTap(1);
                yield return null;
                Click(gm.GameplayHudController, "PauseButton");
                yield return null;
                Click(gm.PauseMenuController, "SoundToggle");
                Click(gm.PauseMenuController, "SoundToggle");
                Click(gm.PauseMenuController, "MusicToggle");
                Click(gm.PauseMenuController, "MusicToggle");
                Click(gm.PauseMenuController, "ResumeButton");
                yield return null;
                Assert.AreEqual(GameState.Playing, gm.StateManager.CurrentState);

                // Game over buttons.
                yield return Crash(gm);
                Assert.DoesNotThrow(() => Click(gm.GameOverController, "ShareButton"));
                Click(gm.GameOverController, "HomeButton");
                yield return null;
                Assert.AreEqual(GameState.MainMenu, gm.StateManager.CurrentState);
                Click(gm.MainMenuController, "PlayButton");
                yield return null;
                gm.TutorialController.SimulateDirectionalTap(1);
                yield return null;
                yield return Crash(gm);
                Click(gm.GameOverController, "PlayAgainButton");
                yield return null;
                Assert.AreEqual(GameState.Ready, gm.StateManager.CurrentState);

                // Android back button: Ready -> MainMenu.
                gm.HandleBackNavigation();
                Assert.AreEqual(GameState.MainMenu, gm.StateManager.CurrentState);
            }
            finally
            {
                gm.Config.androidStoreUrl = savedUrl;
                gm.Config.iosStoreUrl = savedIosUrl;
            }
        }

        [UnityTest]
        public IEnumerator Scenes_AllPreviewScenesLoadWithoutErrors()
        {
#if UNITY_EDITOR
            string[] scenes = { "MainMenu", "Tutorial", "Gameplay", "Pause", "GameOver", "Settings" };
            foreach (string s in scenes)
            {
                AsyncOperation op = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                    $"Assets/Scenes/{s}.unity", new LoadSceneParameters(LoadSceneMode.Single));
                while (!op.isDone) yield return null;
                yield return null;
                yield return null;
                Assert.AreEqual(s, SceneManager.GetActiveScene().name);
                Assert.IsNotNull(Object.FindFirstObjectByType<ScreenPreviewBootstrap>(), $"{s} has its preview bootstrap");
            }
#else
            yield return null;
#endif
        }

        [UnityTest]
        public IEnumerator Soak_AutoplayRecyclesObstaclesWithoutCreatingObjectsOrLeaking()
        {
            GameManager gm = null;
            yield return LoadGame(g => gm = g);
            gm.SaveManager.SetHowToPlaySeen(true);
            gm.SaveManager.SetTutorialCompleted(true);

            AutoPilot bot = gm.gameObject.AddComponent<AutoPilot>();
            bot.Enable(gm);
            PerformanceProbe probe = gm.gameObject.AddComponent<PerformanceProbe>();
            int createdAtStart = gm.ObstacleManager.Spawner.TotalCreated;
            probe.Begin(gm, bot, 40f, Path.Combine(Application.dataPath, "../Builds/Performance/editor_soak.md"));

            while (!probe.IsFinished) yield return null;
            bot.Disable();
            PerformanceReport r = probe.Report;
            TestContext.WriteLine(PerformanceProbe.ToMarkdown(r));

            Assert.Greater(r.runs + (gm.StateManager.IsPlaying ? 1 : 0), 0, "Autoplay must complete runs.");
            Assert.Greater(r.totalScore + gm.ScoreManager.CurrentScore, 0, "Autoplay must score.");
            Assert.Greater(gm.ObstacleManager.RecycledCount, 0, "Gates must be recycled.");
            Assert.AreEqual(createdAtStart, gm.ObstacleManager.Spawner.TotalCreated, "No obstacle objects created during gameplay.");
            Assert.Less(r.monoUsedEnd - r.monoUsedStart, 8L * 1024 * 1024, "Managed heap must not grow unbounded.");
        }
    }
}
