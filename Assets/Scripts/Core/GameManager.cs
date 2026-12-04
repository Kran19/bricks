using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace AmazingBricks
{
    /// <summary>
    /// Central orchestrator. Owns the state machine flow
    /// <c>Loading → MainMenu → Ready → Playing ⇄ Paused → GameOver → Ready/MainMenu</c> and routes UI events to
    /// gameplay systems. UI controllers never talk to gameplay directly; gameplay never touches UI.
    /// The whole game lives in one scene, so screen changes are panel transitions (no scene loads).
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private GameConfig config;
        [SerializeField] private DifficultyConfig difficultyConfig;
        [SerializeField] private Sprite obstacleSquareSprite;

        [Header("Core Systems")]
        [SerializeField] private GameStateManager stateManager;
        [SerializeField] private SaveManager saveManager;
        [SerializeField] private AudioManager audioManager;
        [SerializeField] private HapticsManager hapticsManager;
        [SerializeField] private ScoreManager scoreManager;
        [SerializeField] private DifficultyManager difficultyManager;
        [SerializeField] private ShareManager shareManager;

        [Header("Gameplay")]
        [SerializeField] private CameraFollow cameraFollow;
        [SerializeField] private PlayerController playerController;
        [SerializeField] private ObstacleManager obstacleManager;
        [SerializeField] private ObstacleSpawner obstacleSpawner;

        [Header("UI Controllers")]
        [SerializeField] private MainMenuController mainMenuController;
        [SerializeField] private SettingsController settingsController;
        [SerializeField] private TutorialController tutorialController;
        [SerializeField] private GameplayHudController gameplayHudController;
        [SerializeField] private PauseMenuController pauseMenuController;
        [SerializeField] private GameOverController gameOverController;

        private bool _isInitialized;
        private int _lastRunStartFrame = -1;
        private TutorialCoach _coach;
        private int _forcedSeed;
        private AdMobManager _adMob;
        private bool _reviveUsedThisRun;

        public GameConfig Config => config;
        public GameStateManager StateManager => stateManager;
        public SaveManager SaveManager => saveManager;
        public AudioManager AudioManager => audioManager;
        public HapticsManager HapticsManager => hapticsManager;
        public ScoreManager ScoreManager => scoreManager;
        public DifficultyManager DifficultyManager => difficultyManager;
        public PlayerController PlayerController => playerController;
        public ObstacleManager ObstacleManager => obstacleManager;
        public CameraFollow CameraFollow => cameraFollow;
        public MainMenuController MainMenuController => mainMenuController;
        public SettingsController SettingsController => settingsController;
        public TutorialController TutorialController => tutorialController;
        public GameplayHudController GameplayHudController => gameplayHudController;
        public PauseMenuController PauseMenuController => pauseMenuController;
        public GameOverController GameOverController => gameOverController;
        public TutorialCoach Coach => _coach;
        public bool IsPaused => stateManager != null && stateManager.IsPaused;
        public RunSummary LastRunSummary { get; private set; }

        private void Awake()
        {
            ConfigureMobileRuntimeDefaults();
        }

        private void Start()
        {
            InitializeIfNeeded();
        }

        public void ConfigureReferences(
            GameConfig gameConfig,
            Sprite squareSprite,
            GameStateManager stateMgr,
            SaveManager saveMgr,
            AudioManager audioMgr,
            ScoreManager scoreMgr,
            DifficultyManager diffMgr,
            ShareManager shareMgr,
            CameraFollow camFollow,
            PlayerController playerCtrl,
            ObstacleManager obsMgr,
            ObstacleSpawner obsSpawner)
        {
            config = gameConfig;
            obstacleSquareSprite = squareSprite;
            stateManager = stateMgr;
            saveManager = saveMgr;
            audioManager = audioMgr;
            scoreManager = scoreMgr;
            difficultyManager = diffMgr;
            shareManager = shareMgr;
            cameraFollow = camFollow;
            playerController = playerCtrl;
            obstacleManager = obsMgr;
            obstacleSpawner = obsSpawner;
        }

        public void ConfigureExtras(DifficultyConfig difficulty, HapticsManager haptics)
        {
            difficultyConfig = difficulty;
            hapticsManager = haptics;
        }

        public void ConfigureUI(
            MainMenuController menu,
            TutorialController tutorial,
            GameplayHudController hud,
            PauseMenuController pause,
            GameOverController gameOver,
            SettingsController settings = null)
        {
            mainMenuController = menu;
            tutorialController = tutorial;
            gameplayHudController = hud;
            pauseMenuController = pause;
            gameOverController = gameOver;
            if (settings != null) settingsController = settings;
        }

        /// <summary>Loading phase: restore saves, initialise systems, pre-warm pools, then show the main menu.</summary>
        public void InitializeIfNeeded()
        {
            if (_isInitialized) return;
            _isInitialized = true;

            saveManager?.Load();
            audioManager?.Initialize(saveManager, config);
            hapticsManager?.Initialize(config, saveManager);
            scoreManager?.Initialize(config, saveManager);
            difficultyManager?.Initialize(config, difficultyConfig);
            cameraFollow?.Initialize(config, playerController != null ? playerController.transform : null);
            playerController?.Initialize(config, cameraFollow);
            obstacleManager?.Initialize(config, obstacleSpawner, difficultyManager, cameraFollow, obstacleSquareSprite,
                playerController != null ? playerController.transform : null);
            _coach = new TutorialCoach(config != null ? config.tutorialCompletionScore : 3);
            InitializeAdMob();

            SubscribeEvents();
            EnterMainMenu();
        }

        private void InitializeAdMob()
        {
            _adMob = AdMobManager.EnsureInstance();
            if (_adMob == null) return;
            _adMob.OnRewardedAvailabilityChangedEvent -= HandleRewardedAvailabilityChanged;
            _adMob.OnRewardedAvailabilityChangedEvent += HandleRewardedAvailabilityChanged;
            _adMob.Initialize(autoShowInitialAppOpen: true);
        }

        private void OnDestroy()
        {
            if (_adMob != null)
            {
                _adMob.OnRewardedAvailabilityChangedEvent -= HandleRewardedAvailabilityChanged;
            }
            UnsubscribeEvents();
            Time.timeScale = 1f;
        }

        private void SubscribeEvents()
        {
            UnsubscribeEvents();

            if (mainMenuController != null)
            {
                mainMenuController.OnPlayClicked += HandlePlayClicked;
                mainMenuController.OnRateClicked += HandleRateClicked;
                mainMenuController.OnShareClicked += HandleMenuShareClicked;
                mainMenuController.OnSettingsClicked += HandleSettingsClicked;
                mainMenuController.OnSoundToggleClicked += HandleSoundToggleClicked;
                mainMenuController.OnMusicToggleClicked += HandleMusicToggleClicked;
            }

            if (settingsController != null)
            {
                settingsController.OnCloseClicked += HandleSettingsClose;
                settingsController.OnHowToPlayClicked += HandleSettingsHowToPlay;
                settingsController.OnSoundToggleClicked += HandleSoundToggleClicked;
                settingsController.OnMusicToggleClicked += HandleMusicToggleClicked;
                settingsController.OnHapticsToggleClicked += HandleHapticsToggleClicked;
            }

            if (tutorialController != null)
            {
                tutorialController.OnFirstTapDirection += HandleTutorialFirstTap;
                tutorialController.OnContinue += HandleTutorialContinue;
            }

            if (gameplayHudController != null) gameplayHudController.OnPauseClicked += HandlePauseClicked;

            if (pauseMenuController != null)
            {
                pauseMenuController.OnResumeClicked += HandleResumeClicked;
                pauseMenuController.OnRestartClicked += HandleRestartClicked;
                pauseMenuController.OnHomeClicked += HandleHomeClicked;
                pauseMenuController.OnSoundToggleClicked += HandleSoundToggleClicked;
                pauseMenuController.OnMusicToggleClicked += HandleMusicToggleClicked;
            }

            if (gameOverController != null)
            {
                gameOverController.OnRestartClicked += HandleRestartClicked;
                gameOverController.OnHomeClicked += HandleHomeClicked;
                gameOverController.OnShareClicked += HandleShareClicked;
                gameOverController.OnContinueAdClicked += HandleContinueAdClicked;
            }

            if (playerController != null)
            {
                playerController.OnPlayerJumped += HandlePlayerJumped;
                playerController.OnPlayerDied += HandlePlayerDied;
                playerController.OnPlayerPassedGate += HandlePlayerPassedGate;
            }

            if (scoreManager != null)
            {
                scoreManager.OnScoreChanged += HandleScoreChanged;
                scoreManager.OnBestScoreChanged += HandleBestScoreChanged;
                scoreManager.OnNewRecord += HandleNewRecord;
            }

            if (difficultyManager != null) difficultyManager.OnBandChanged += HandleBandChanged;
            if (audioManager != null) audioManager.OnAudioPreferencesChanged += HandleAudioPreferencesChanged;
        }

        private void UnsubscribeEvents()
        {
            if (mainMenuController != null)
            {
                mainMenuController.OnPlayClicked -= HandlePlayClicked;
                mainMenuController.OnRateClicked -= HandleRateClicked;
                mainMenuController.OnShareClicked -= HandleMenuShareClicked;
                mainMenuController.OnSettingsClicked -= HandleSettingsClicked;
                mainMenuController.OnSoundToggleClicked -= HandleSoundToggleClicked;
                mainMenuController.OnMusicToggleClicked -= HandleMusicToggleClicked;
            }

            if (settingsController != null)
            {
                settingsController.OnCloseClicked -= HandleSettingsClose;
                settingsController.OnHowToPlayClicked -= HandleSettingsHowToPlay;
                settingsController.OnSoundToggleClicked -= HandleSoundToggleClicked;
                settingsController.OnMusicToggleClicked -= HandleMusicToggleClicked;
                settingsController.OnHapticsToggleClicked -= HandleHapticsToggleClicked;
            }

            if (tutorialController != null)
            {
                tutorialController.OnFirstTapDirection -= HandleTutorialFirstTap;
                tutorialController.OnContinue -= HandleTutorialContinue;
            }

            if (gameplayHudController != null) gameplayHudController.OnPauseClicked -= HandlePauseClicked;

            if (pauseMenuController != null)
            {
                pauseMenuController.OnResumeClicked -= HandleResumeClicked;
                pauseMenuController.OnRestartClicked -= HandleRestartClicked;
                pauseMenuController.OnHomeClicked -= HandleHomeClicked;
                pauseMenuController.OnSoundToggleClicked -= HandleSoundToggleClicked;
                pauseMenuController.OnMusicToggleClicked -= HandleMusicToggleClicked;
            }

            if (gameOverController != null)
            {
                gameOverController.OnRestartClicked -= HandleRestartClicked;
                gameOverController.OnHomeClicked -= HandleHomeClicked;
                gameOverController.OnShareClicked -= HandleShareClicked;
                gameOverController.OnContinueAdClicked -= HandleContinueAdClicked;
            }

            if (playerController != null)
            {
                playerController.OnPlayerJumped -= HandlePlayerJumped;
                playerController.OnPlayerDied -= HandlePlayerDied;
                playerController.OnPlayerPassedGate -= HandlePlayerPassedGate;
            }

            if (scoreManager != null)
            {
                scoreManager.OnScoreChanged -= HandleScoreChanged;
                scoreManager.OnBestScoreChanged -= HandleBestScoreChanged;
                scoreManager.OnNewRecord -= HandleNewRecord;
            }

            if (difficultyManager != null) difficultyManager.OnBandChanged -= HandleBandChanged;
            if (audioManager != null) audioManager.OnAudioPreferencesChanged -= HandleAudioPreferencesChanged;
        }

        private void ConfigureMobileRuntimeDefaults()
        {
            Application.targetFrameRate = config != null ? config.targetFrameRate : 60;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.orientation = ScreenOrientation.Portrait;
            Screen.autorotateToPortrait = true;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = false;
            Screen.autorotateToLandscapeRight = false;
        }

        private void Update()
        {
            if (WasBackButtonPressed()) HandleBackNavigation();

            if (_coach != null && _coach.IsActive && stateManager != null && stateManager.IsPlaying && playerController != null)
            {
                string hint = _coach.OnPlayerProgress(playerController.transform.position.y, playerController.JumpCount);
                if (hint != null) gameplayHudController?.ShowHint(hint);
            }
        }

        // ------------------------------------------------------------------ Mobile lifecycle

        private void OnApplicationPause(bool paused)
        {
            HandleApplicationPause(paused);
            bool canShowAppOpen = stateManager == null || (!stateManager.IsPlaying && !stateManager.IsLoading);
            _adMob?.NotifyApplicationPaused(paused, canShowAppOpen);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && !Application.isEditor) HandleApplicationPause(true);
        }

        private void OnApplicationQuit()
        {
            scoreManager?.CommitBestScore();
        }

        /// <summary>
        /// Interruption handling (calls, notifications, app switch): an active run is paused (never lost) and the
        /// best score is flushed to disk immediately.
        /// </summary>
        public void HandleApplicationPause(bool paused)
        {
            if (!paused) return;
            scoreManager?.CommitBestScore();
            if (stateManager != null && stateManager.IsPlaying) PauseGame();
        }

        private static bool WasBackButtonPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Escape)) return true;
#endif
            return false;
        }

        public void HandleBackNavigation()
        {
            if (stateManager == null) return;

            if (settingsController != null && settingsController.IsVisible)
            {
                HandleSettingsClose();
                return;
            }

            switch (stateManager.CurrentState)
            {
                case GameState.MainMenu:
#if UNITY_ANDROID && !UNITY_EDITOR
                    Application.Quit();
#endif
                    break;
                case GameState.Playing:
                    PauseGame();
                    break;
                case GameState.Paused:
                    ResumeGame();
                    break;
                case GameState.Ready:
                case GameState.GameOver:
                    audioManager?.PlayButtonClick();
                    EnterMainMenu();
                    break;
            }
        }

        // ------------------------------------------------------------------ Flow

        public void EnterMainMenu()
        {
            if (stateManager != null && !stateManager.TrySetState(GameState.MainMenu)) return;

            Time.timeScale = 1f;
            scoreManager?.CommitBestScore();
            _coach?.Stop();

            if (cameraFollow != null)
            {
                cameraFollow.SetFollowEnabled(false);
                cameraFollow.ResetPosition();
            }

            if (playerController != null)
            {
                playerController.SetInputEnabled(false);
                playerController.PrepareForRun(false);
            }

            obstacleManager?.ResetAndPrimeObstacles(false);
            audioManager?.SetMusicDucked(false);

            gameplayHudController?.SetVisible(false);
            pauseMenuController?.Hide();
            tutorialController?.Hide();
            gameOverController?.Hide();
            settingsController?.Hide();
            RefreshMainMenuData();
            mainMenuController?.SetVisible(true);
            _adMob?.SetBannerVisible(true);
        }

        public void StartNewRun() => StartNewRun(false);

        /// <summary>
        /// Prepares a clean run and enters <see cref="GameState.Ready"/>. The illustrated HOW TO PLAY screen shows
        /// the first time (or when forced); afterwards only the short TAP cue is shown.
        /// Duplicate calls in the same frame (double taps on Play/Restart) are ignored.
        /// </summary>
        public void StartNewRun(bool forceInstructions)
        {
            if (Time.frameCount == _lastRunStartFrame) return;
            if (stateManager != null && !stateManager.TrySetState(GameState.Ready)) return;
            _lastRunStartFrame = Time.frameCount;
            _reviveUsedThisRun = false;

            _adMob?.CancelInitialAppOpen();
            _adMob?.SetBannerVisible(false);

            Time.timeScale = 1f;
            scoreManager?.CommitBestScore();
            _coach?.Stop();

            mainMenuController?.SetVisible(false);
            settingsController?.Hide();
            gameOverController?.Hide();
            pauseMenuController?.Hide();
            audioManager?.SetMusicDucked(false);

            // Reset ALL temporary gameplay data.
            scoreManager?.ResetCurrentScore();
            difficultyManager?.ResetDifficulty();

            if (cameraFollow != null)
            {
                cameraFollow.ResetPosition();
                cameraFollow.SetFollowEnabled(false);
            }

            if (playerController != null)
            {
                playerController.PrepareForRun(true);
                playerController.SetInputEnabled(false);
                playerController.Physics.SetSpeedMultiplier(difficultyManager != null ? difficultyManager.SpeedMultiplier : 1f);
            }

            // Prime initial Score-0 gates immediately so obstacles are visible on screen from the very first second
            // (zero empty starting screen), while keeping continuous spawning paused until the player taps to jump.
            obstacleManager?.ResetAndPrimeObstacles(true, _forcedSeed, activateSpawning: false);

            gameplayHudController?.SetVisible(true);
            gameplayHudController?.ResetRunState(CurrentBest);
            gameplayHudController?.SetPauseAvailable(false);

            bool showInstructions = forceInstructions || saveManager == null || !saveManager.HowToPlaySeen;
            bool showReady = showInstructions || config == null || config.showReadyTutorialBeforeFirstTap;

            if (showReady && tutorialController != null)
            {
                tutorialController.Show(showInstructions);
            }
            else
            {
                BeginActiveGameplay(0);
            }
        }

        public void ShowHowToPlay() => StartNewRun(true);

        /// <summary>Test hook: forces a deterministic obstacle seed for subsequent runs (0 = random).</summary>
        public void SetObstacleSeedForTesting(int seed) => _forcedSeed = seed;

        private void BeginActiveGameplay(int initialJumpDirection)
        {
            if (stateManager != null && !stateManager.TrySetState(GameState.Playing)) return;

            tutorialController?.Hide();
            if (obstacleManager != null && obstacleManager.ActiveGateCount > 0)
            {
                obstacleManager.SetSpawningActive(true);
                obstacleManager.EnsureGatesSpawnedAhead();
            }
            else
            {
                obstacleManager?.ResetAndPrimeObstacles(true, _forcedSeed, activateSpawning: true);
            }
            cameraFollow?.SetFollowEnabled(true);
            gameplayHudController?.SetPauseAvailable(true);
            saveManager?.IncrementGamesPlayed();

            if (playerController != null)
            {
                playerController.SetInputEnabled(true);
                if (initialJumpDirection != 0) playerController.TriggerJump(initialJumpDirection);
            }

            string hint = _coach?.Begin(saveManager != null && saveManager.TutorialCompleted,
                playerController != null ? playerController.transform.position.y : 0f);
            if (hint != null) gameplayHudController?.ShowHint(hint);
            else gameplayHudController?.HideHint();
        }

        public void PauseGame()
        {
            if (stateManager == null || !stateManager.IsPlaying) return;
            if (!stateManager.TrySetState(GameState.Paused)) return;

            Time.timeScale = 0f;
            scoreManager?.CommitBestScore();
            playerController?.SetInputEnabled(false);
            gameplayHudController?.SetPauseAvailable(false);
            audioManager?.SetMusicDucked(true);

            bool soundOn = audioManager == null || audioManager.SoundEnabled;
            bool musicOn = audioManager == null || audioManager.MusicEnabled;
            pauseMenuController?.Show(soundOn, musicOn);
            _adMob?.SetBannerVisible(true);
        }

        public void ResumeGame()
        {
            if (stateManager == null || !stateManager.IsPaused) return;
            if (!stateManager.TrySetState(GameState.Playing)) return;

            pauseMenuController?.Hide();
            _adMob?.SetBannerVisible(false);
            Time.timeScale = 1f;
            playerController?.SetInputEnabled(true);
            gameplayHudController?.SetPauseAvailable(true);
            audioManager?.SetMusicDucked(false);
        }

        /// <summary>Ends the run. Guaranteed to execute at most once per run (state machine guard).</summary>
        public void TriggerGameOver()
        {
            if (stateManager != null && !stateManager.TrySetState(GameState.GameOver)) return;

            Time.timeScale = 1f;
            _coach?.Stop();

            if (playerController != null)
            {
                playerController.SetInputEnabled(false);
                playerController.SetVisible(false);
            }

            cameraFollow?.SetFollowEnabled(false);
            // Freeze active obstacles and stop spawning immediately so the impact scene stays legible.
            obstacleManager?.FreezeActiveObstacles();

            gameplayHudController?.SetVisible(false);
            pauseMenuController?.Hide();
            tutorialController?.Hide();
            audioManager?.SetMusicDucked(true);

            RunSummary summary = scoreManager != null ? scoreManager.BuildRunSummary() : default;
            scoreManager?.CommitBestScore();
            if (saveManager != null)
            {
                DifficultyTier tier = difficultyManager != null ? difficultyManager.CurrentTier : DifficultyTier.VeryEasy;
                saveManager.RecordRunStats(summary.score, tier);
            }
            LastRunSummary = summary;

            audioManager?.PlayGameOver();
            gameOverController?.Show(summary.score, summary.bestScore, summary.medal, summary.isNewBest);
            if (summary.isNewBest) audioManager?.PlayNewRecord();

            _adMob?.NotifyGameOver();
            _adMob?.SetBannerVisible(true);
            UpdateRewardedContinueButton();
        }

        private bool CanOfferRewardedContinue =>
            !_reviveUsedThisRun
            && stateManager != null
            && stateManager.IsGameOver
            && scoreManager != null
            && scoreManager.CurrentScore > 0
            && _adMob != null
            && _adMob.IsRewardedReady;

        private void UpdateRewardedContinueButton()
        {
            gameOverController?.SetRewardedContinueAvailable(CanOfferRewardedContinue);
        }

        private void HandleRewardedAvailabilityChanged(bool available)
        {
            if (stateManager != null && stateManager.IsGameOver)
            {
                UpdateRewardedContinueButton();
            }
        }

        /// <summary>Continues the current run after a rewarded ad without resetting score or difficulty.</summary>
        public void ReviveCurrentRun()
        {
            if (stateManager != null && !stateManager.TrySetState(GameState.Ready)) return;

            _reviveUsedThisRun = true;
            _lastRunStartFrame = Time.frameCount;
            Time.timeScale = 1f;

            _adMob?.SetBannerVisible(false);
            gameOverController?.Hide();
            pauseMenuController?.Hide();
            settingsController?.Hide();
            audioManager?.SetMusicDucked(false);

            if (cameraFollow != null)
            {
                cameraFollow.ResetPosition();
                cameraFollow.SetFollowEnabled(false);
            }

            if (playerController != null)
            {
                playerController.PrepareForRun(true);
                playerController.SetInputEnabled(false);
                playerController.Physics.SetSpeedMultiplier(difficultyManager != null ? difficultyManager.SpeedMultiplier : 1f);
            }

            obstacleManager?.ResetAndPrimeObstacles(true, _forcedSeed, activateSpawning: false);

            gameplayHudController?.SetVisible(true);
            int keptScore = scoreManager != null ? scoreManager.CurrentScore : 0;
            bool isNewBest = scoreManager != null && scoreManager.IsNewBestThisRun && keptScore > 0;
            gameplayHudController?.UpdateDisplay(keptScore, CurrentBest, isNewBest);
            gameplayHudController?.SetPauseAvailable(false);

            if (tutorialController != null)
            {
                tutorialController.Show(false);
            }
            else
            {
                BeginActiveGameplay(0);
            }
        }

        private int CurrentBest => scoreManager != null ? scoreManager.BestScore : (saveManager != null ? saveManager.BestScore : 0);

        // ------------------------------------------------------------------ UI handlers

        private void HandlePlayClicked()
        {
            audioManager?.PlayButtonClick();
            StartNewRun();
        }

        private void HandleSettingsClicked()
        {
            audioManager?.PlayButtonClick();
            if (stateManager != null && !stateManager.IsMainMenu) return;
            settingsController?.Show(
                audioManager == null || audioManager.SoundEnabled,
                audioManager == null || audioManager.MusicEnabled,
                hapticsManager == null || hapticsManager.Enabled);
        }

        private void HandleSettingsClose()
        {
            audioManager?.PlayButtonClick();
            settingsController?.Hide();
        }

        private void HandleSettingsHowToPlay()
        {
            audioManager?.PlayButtonClick();
            settingsController?.Hide();
            ShowHowToPlay();
        }

        private void HandleHapticsToggleClicked()
        {
            hapticsManager?.Toggle();
            audioManager?.PlayButtonClick();
            RefreshToggles();
        }

        private void HandleRateClicked()
        {
            audioManager?.PlayButtonClick();
            if (config == null) return;
#if UNITY_IOS
            string url = config.iosStoreUrl;
#else
            string url = config.androidStoreUrl;
#endif
            if (!string.IsNullOrEmpty(url)) Application.OpenURL(url);
        }

        private void HandleMenuShareClicked()
        {
            audioManager?.PlayButtonClick();
            int best = CurrentBest;
            shareManager?.ShareScore(best, best);
#if UNITY_EDITOR || UNITY_STANDALONE
            mainMenuController?.ShowShareFeedback("COPIED!");
#endif
        }

        private void HandleSoundToggleClicked() => audioManager?.ToggleSound();
        private void HandleMusicToggleClicked() => audioManager?.ToggleMusic();

        private void HandleTutorialContinue()
        {
            audioManager?.PlayButtonClick();
            saveManager?.SetHowToPlaySeen(true);
        }

        private void HandleTutorialFirstTap(int direction)
        {
            saveManager?.SetHowToPlaySeen(true);
            BeginActiveGameplay(direction);
        }

        private void HandlePauseClicked()
        {
            audioManager?.PlayButtonClick();
            PauseGame();
        }

        private void HandleResumeClicked()
        {
            audioManager?.PlayButtonClick();
            ResumeGame();
        }

        private void HandleRestartClicked()
        {
            audioManager?.PlayButtonClick();
            if (stateManager != null && stateManager.IsGameOver && _adMob != null)
            {
                _adMob.TryShowInterstitialIfDue(() => StartNewRun());
                return;
            }

            StartNewRun();
        }

        private void HandleHomeClicked()
        {
            audioManager?.PlayButtonClick();
            if (stateManager != null && stateManager.IsGameOver && _adMob != null)
            {
                _adMob.TryShowInterstitialIfDue(EnterMainMenu);
                return;
            }

            EnterMainMenu();
        }

        private void HandleContinueAdClicked()
        {
            audioManager?.PlayButtonClick();
            if (!CanOfferRewardedContinue) return;
            gameOverController?.SetRewardedContinueAvailable(false);
            _adMob.TryShowRewarded(ReviveCurrentRun, UpdateRewardedContinueButton);
        }

        private void HandleShareClicked()
        {
            audioManager?.PlayButtonClick();
            int current = scoreManager != null ? scoreManager.CurrentScore : 0;
            shareManager?.ShareScore(current, CurrentBest);
#if UNITY_EDITOR || UNITY_STANDALONE
            gameOverController?.ShowShareFeedback("COPIED!");
#endif
        }

        // ------------------------------------------------------------------ Gameplay handlers

        private void HandlePlayerJumped(int direction) => audioManager?.PlayJump();

        private void HandlePlayerPassedGate(ObstacleGate gate)
        {
            if (stateManager == null || !stateManager.IsPlaying || gate == null) return;

            if (gate.TryConsumeScore() && scoreManager != null && scoreManager.TryAddPointForGate(gate.GateId))
            {
                audioManager?.PlayScore();
                hapticsManager?.Pulse(HapticKind.Light);
                difficultyManager?.UpdateDifficultyForScore(scoreManager.CurrentScore);
                playerController?.Physics.SetSpeedMultiplier(difficultyManager != null ? difficultyManager.SpeedMultiplier : 1f);

                if (_coach != null && _coach.IsActive)
                {
                    string msg = _coach.OnScore(scoreManager.CurrentScore, out bool completed);
                    if (completed)
                    {
                        saveManager?.SetTutorialCompleted(true);
                        gameplayHudController?.HideHint();
                        gameplayHudController?.ShowToast(msg);
                    }
                    else if (msg != null)
                    {
                        gameplayHudController?.ShowHint(msg);
                    }
                }
            }
        }

        private void HandleBandChanged(DifficultyTier previous, DifficultyTier current)
        {
            // Keep gameplay HUD clean and minimalist on every score (no intrusive coarse band pop-up banners).
        }

        private void HandleNewRecord(int best)
        {
            if (stateManager == null || !stateManager.IsPlaying) return;
            audioManager?.PlayNewRecord();
            hapticsManager?.Pulse(HapticKind.Medium);
        }

        private void HandlePlayerDied()
        {
            if (stateManager == null || !stateManager.IsPlaying) return;
            audioManager?.PlayCollision();
            hapticsManager?.Pulse(HapticKind.Heavy);
            TriggerGameOver();
        }

        private void HandleScoreChanged(int newScore)
        {
            if (gameplayHudController == null) return;
            bool isNewBest = scoreManager != null && scoreManager.IsNewBestThisRun && newScore > 0;
            gameplayHudController.UpdateDisplay(newScore, CurrentBest, isNewBest);
        }

        private void HandleBestScoreChanged(int newBest)
        {
            if (stateManager != null && stateManager.IsMainMenu) RefreshMainMenuData();
        }

        private void HandleAudioPreferencesChanged(bool soundEnabled, bool musicEnabled) => RefreshToggles();

        private void RefreshToggles()
        {
            bool soundOn = audioManager != null ? audioManager.SoundEnabled : (saveManager == null || saveManager.SoundEnabled);
            bool musicOn = audioManager != null ? audioManager.MusicEnabled : (saveManager == null || saveManager.MusicEnabled);
            bool hapticsOn = hapticsManager != null ? hapticsManager.Enabled : (saveManager == null || saveManager.HapticsEnabled);
            mainMenuController?.UpdateAudioToggles(soundOn, musicOn);
            pauseMenuController?.UpdateAudioToggles(soundOn, musicOn);
            settingsController?.UpdateToggles(soundOn, musicOn, hapticsOn);
        }

        private void RefreshMainMenuData()
        {
            if (mainMenuController != null)
            {
                int best = CurrentBest;
                RewardProgress progress = config != null
                    ? config.GetRewardProgress(best)
                    : new RewardProgress { current = RewardMedalType.None };
                mainMenuController.UpdateBestScore(best, progress);
            }

            RefreshToggles();
        }
    }
}
