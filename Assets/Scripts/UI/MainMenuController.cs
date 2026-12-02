using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AmazingBricks
{
    public class MainMenuController : MonoBehaviour
    {
        [Header("Root")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private UIPanelAnimator panelAnimator;

        [Header("Actions")]
        [SerializeField] private Button playButton;
        [SerializeField] private ThemedButton rateButton;
        [SerializeField] private ThemedButton shareButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private ThemedIconToggle soundToggle;
        [SerializeField] private ThemedIconToggle musicToggle;

        [Header("Best Score & Reward Preview")]
        [SerializeField] private TMP_Text bestScoreValueText;
        [SerializeField] private MedalBadgeView medalBadge;
        [SerializeField] private TMP_Text rewardCaptionText;
        [SerializeField] private TMP_Text nextRewardText;
        [SerializeField] private RectTransform progressFill;
        [SerializeField] private float progressTrackWidth = 300f;

        private float _shareFeedbackTimer;

        public event Action OnPlayClicked;
        public event Action OnRateClicked;
        public event Action OnShareClicked;
        public event Action OnSettingsClicked;
        public event Action OnSoundToggleClicked;
        public event Action OnMusicToggleClicked;

        public bool IsVisible => panelRoot != null && panelRoot.activeSelf;

        public void ConfigureReferences(
            GameObject root,
            UIPanelAnimator animator,
            Button play,
            ThemedButton rate,
            ThemedButton share,
            Button settings,
            ThemedIconToggle sound,
            ThemedIconToggle music,
            TMP_Text bestValue,
            MedalBadgeView medal,
            TMP_Text rewardCaption,
            TMP_Text nextReward,
            RectTransform fill,
            float trackWidth)
        {
            Unbind();
            panelRoot = root;
            panelAnimator = animator;
            playButton = play;
            rateButton = rate;
            shareButton = share;
            settingsButton = settings;
            soundToggle = sound;
            musicToggle = music;
            bestScoreValueText = bestValue;
            medalBadge = medal;
            rewardCaptionText = rewardCaption;
            nextRewardText = nextReward;
            progressFill = fill;
            progressTrackWidth = trackWidth;
            Bind();
        }

        private void Awake() => Bind();
        private void OnDestroy() => Unbind();

        private void Bind()
        {
            Unbind();
            if (playButton != null) playButton.onClick.AddListener(HandlePlay);
            if (rateButton != null) rateButton.Button.onClick.AddListener(HandleRate);
            if (shareButton != null) shareButton.Button.onClick.AddListener(HandleShare);
            if (settingsButton != null) settingsButton.onClick.AddListener(HandleSettings);
            if (soundToggle != null) soundToggle.Clicked += HandleSound;
            if (musicToggle != null) musicToggle.Clicked += HandleMusic;
        }

        private void Unbind()
        {
            if (playButton != null) playButton.onClick.RemoveListener(HandlePlay);
            if (rateButton != null) rateButton.Button.onClick.RemoveListener(HandleRate);
            if (shareButton != null) shareButton.Button.onClick.RemoveListener(HandleShare);
            if (settingsButton != null) settingsButton.onClick.RemoveListener(HandleSettings);
            if (soundToggle != null) soundToggle.Clicked -= HandleSound;
            if (musicToggle != null) musicToggle.Clicked -= HandleMusic;
        }

        public void SetVisible(bool visible)
        {
            if (panelRoot == null) return;
            panelRoot.SetActive(visible);
            if (visible && panelAnimator != null)
            {
                panelAnimator.PlayEntrance();
            }
        }

        public void SnapAnimationsToRest()
        {
            if (panelAnimator != null) panelAnimator.SnapToVisible();
        }

        public void UpdateBestScore(int bestScore, RewardProgress progress)
        {
            if (bestScoreValueText != null)
            {
                bestScoreValueText.text = bestScore.ToString();
            }

            if (medalBadge != null)
            {
                medalBadge.SetMedal(progress.current, false);
            }

            if (rewardCaptionText != null)
            {
                rewardCaptionText.text = MedalStyle.GetCaption(progress.current);
            }

            if (nextRewardText != null)
            {
                nextRewardText.text = progress.hasNext
                    ? $"{MedalStyle.GetCaption(progress.next)} AT {progress.nextThreshold}"
                    : "ALL MEDALS EARNED";
            }

            if (progressFill != null)
            {
                float w = Mathf.Max(progressFill.rect.height, progressTrackWidth * Mathf.Clamp01(progress.fraction));
                progressFill.sizeDelta = new Vector2(w, progressFill.sizeDelta.y);
            }
        }

        public void UpdateAudioToggles(bool soundEnabled, bool musicEnabled)
        {
            if (soundToggle != null) soundToggle.SetIsOn(soundEnabled, IsVisible);
            if (musicToggle != null) musicToggle.SetIsOn(musicEnabled, IsVisible);
        }

        public void ShowShareFeedback(string feedbackLabel)
        {
            if (shareButton == null || string.IsNullOrEmpty(feedbackLabel)) return;
            shareButton.SetLabel(feedbackLabel);
            _shareFeedbackTimer = 1.6f;
        }

        private void Update()
        {
            if (_shareFeedbackTimer <= 0f) return;
            _shareFeedbackTimer -= Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (_shareFeedbackTimer <= 0f && shareButton != null)
            {
                shareButton.SetLabel("SHARE");
            }
        }

        private void HandlePlay() => OnPlayClicked?.Invoke();
        private void HandleRate() => OnRateClicked?.Invoke();
        private void HandleShare() => OnShareClicked?.Invoke();
        private void HandleSettings() => OnSettingsClicked?.Invoke();
        private void HandleSound() => OnSoundToggleClicked?.Invoke();
        private void HandleMusic() => OnMusicToggleClicked?.Invoke();
    }
}
