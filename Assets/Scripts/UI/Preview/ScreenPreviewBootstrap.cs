using UnityEngine;

namespace AmazingBricks
{
    public enum PreviewScreen
    {
        MainMenu = 0,
        Tutorial = 1,
        Gameplay = 2,
        Pause = 3,
        GameOver = 4,
        Settings = 5
    }

    /// <summary>
    /// Drives a standalone screen scene (MainMenu / Tutorial / Gameplay / Pause / GameOver) with sample
    /// data so designers can open, play and iterate on a single screen in isolation.
    /// The playable game lives in AmazingBricks.unity.
    /// </summary>
    public class ScreenPreviewBootstrap : MonoBehaviour
    {
        [SerializeField] private PreviewScreen screen;
        [SerializeField] private GameConfig config;
        [SerializeField] private MainMenuController mainMenu;
        [SerializeField] private TutorialController tutorial;
        [SerializeField] private GameplayHudController hud;
        [SerializeField] private PauseMenuController pause;
        [SerializeField] private GameOverController gameOver;
        [SerializeField] private SettingsController settings;
        [SerializeField] private int sampleScore = 16;
        [SerializeField] private int sampleBest = 16;
        [SerializeField] private bool sampleNewBest = true;

        public PreviewScreen Screen => screen;

        public void ConfigureSettings(SettingsController settingsController)
        {
            settings = settingsController;
        }

        public void Configure(
            PreviewScreen previewScreen,
            GameConfig gameConfig,
            MainMenuController menu,
            TutorialController tutorialController,
            GameplayHudController hudController,
            PauseMenuController pauseController,
            GameOverController gameOverController)
        {
            screen = previewScreen;
            config = gameConfig;
            mainMenu = menu;
            tutorial = tutorialController;
            hud = hudController;
            pause = pauseController;
            gameOver = gameOverController;
        }

        private void Start()
        {
            ApplySampleState();
        }

        public void ApplySampleState()
        {
            if (config == null)
            {
                config = Resources.Load<GameConfig>("GameConfig");
            }

            RewardMedalType medal = config != null ? config.EvaluateRewardMedal(sampleScore) : RewardMedalType.Gold;
            RewardProgress progress = config != null ? config.GetRewardProgress(sampleBest) : new RewardProgress { current = medal };

            if (mainMenu != null && (screen == PreviewScreen.MainMenu || screen == PreviewScreen.Settings))
            {
                mainMenu.SetVisible(true);
                mainMenu.UpdateBestScore(sampleBest, progress);
                mainMenu.UpdateAudioToggles(true, true);
            }

            if (tutorial != null && screen == PreviewScreen.Tutorial)
            {
                tutorial.Show(true);
            }

            if (hud != null && (screen == PreviewScreen.Gameplay || screen == PreviewScreen.Pause))
            {
                hud.SetVisible(true);
                hud.ResetRunState(sampleBest);
                hud.UpdateDisplay(7, sampleBest, false);
                hud.SetPauseAvailable(screen == PreviewScreen.Gameplay);
            }

            if (pause != null && screen == PreviewScreen.Pause)
            {
                pause.Show(true, false);
            }

            if (settings != null && screen == PreviewScreen.Settings)
            {
                settings.Show(true, true, true);
            }

            if (gameOver != null && screen == PreviewScreen.GameOver)
            {
                gameOver.Show(sampleScore, sampleBest, medal, sampleNewBest);
            }
        }
    }
}
