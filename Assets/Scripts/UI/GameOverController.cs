using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AmazingBricks
{
    /// <summary>
    /// Results screen with a choreographed entrance: hold (death burst plays) -> panel fades in ->
    /// score counts up -> medal reveal -> NEW BEST badge pops with a confetti burst.
    /// </summary>
    public class GameOverController : MonoBehaviour
    {
        [SerializeField] private UIThemeConfig theme;

        [Header("Root")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private UIPanelAnimator panelAnimator;

        [Header("Results")]
        [SerializeField] private TMP_Text scoreValueText;
        [SerializeField] private ScoreCountUp scoreCountUp;
        [SerializeField] private TMP_Text bestScoreValueText;
        [SerializeField] private MedalBadgeView medalBadge;
        [SerializeField] private TMP_Text rewardCaptionText;

        [Header("New Best")]
        [SerializeField] private GameObject newBestBadgeRoot;
        [SerializeField] private RectTransform newBestBadgeRect;
        [SerializeField] private CelebrationBurst celebration;

        [Header("Actions")]
        [SerializeField] private Button restartButton;
        [SerializeField] private Button homeButton;
        [SerializeField] private ThemedButton shareButton;

        private float _shareFeedbackTimer;
        private float _clock = -1f;
        private float _revealAt;
        private bool _revealed;
        private bool _isNewBest;
        private int _score;
        private RewardMedalType _medal;
        private float _badgePop = -1f;

        public event Action OnRestartClicked;
        public event Action OnHomeClicked;
        public event Action OnShareClicked;

        public bool IsVisible => panelRoot != null && panelRoot.activeSelf;

        public void ConfigureReferences(
            UIThemeConfig themeConfig,
            GameObject root,
            UIPanelAnimator animator,
            TMP_Text scoreText,
            ScoreCountUp countUp,
            TMP_Text bestText,
            MedalBadgeView medal,
            TMP_Text rewardCaption,
            GameObject newBestRoot,
            RectTransform newBestRect,
            CelebrationBurst burst,
            Button restart,
            Button home,
            ThemedButton share)
        {
            Unbind();
            theme = themeConfig;
            panelRoot = root;
            panelAnimator = animator;
            scoreValueText = scoreText;
            scoreCountUp = countUp;
            bestScoreValueText = bestText;
            medalBadge = medal;
            rewardCaptionText = rewardCaption;
            newBestBadgeRoot = newBestRoot;
            newBestBadgeRect = newBestRect;
            celebration = burst;
            restartButton = restart;
            homeButton = home;
            shareButton = share;
            Bind();
        }

        private void Awake() => Bind();
        private void OnDestroy() => Unbind();

        private void Bind()
        {
            Unbind();
            if (restartButton != null) restartButton.onClick.AddListener(HandleRestart);
            if (homeButton != null) homeButton.onClick.AddListener(HandleHome);
            if (shareButton != null) shareButton.Button.onClick.AddListener(HandleShare);
        }

        private void Unbind()
        {
            if (restartButton != null) restartButton.onClick.RemoveListener(HandleRestart);
            if (homeButton != null) homeButton.onClick.RemoveListener(HandleHome);
            if (shareButton != null) shareButton.Button.onClick.RemoveListener(HandleShare);
        }

        public void Show(int currentScore, int bestScore, RewardMedalType medalType, bool isNewBest = false)
        {
            UIThemeConfig t = theme != null ? theme : UIThemeConfig.Active;
            _score = currentScore;
            _isNewBest = isNewBest;
            _medal = medalType;
            _revealed = false;
            _badgePop = -1f;

            if (bestScoreValueText != null) bestScoreValueText.text = bestScore.ToString();
            if (rewardCaptionText != null) rewardCaptionText.text = MedalStyle.GetCaption(medalType);
            if (shareButton != null) shareButton.SetLabel("SHARE");
            _shareFeedbackTimer = 0f;

            if (panelRoot != null) panelRoot.SetActive(true);
            if (panelAnimator != null) panelAnimator.PlayEntrance();

            if (!Application.isPlaying)
            {
                ShowFinalState(currentScore);
                return;
            }

            float entrance = t != null ? t.motion.gameOverEntranceDelay + t.motion.panelFade : 0.64f;
            float countDuration = t != null
                ? Mathf.Clamp(0.25f + currentScore * 0.035f, t.motion.countUpMin, t.motion.countUpMax)
                : 0.8f;

            if (medalBadge != null) medalBadge.SetMedal(medalType, false);
            HideMedalUntilReveal();
            if (newBestBadgeRoot != null) newBestBadgeRoot.SetActive(false);

            if (scoreCountUp != null)
            {
                scoreCountUp.Play(currentScore, countDuration, entrance);
            }
            else if (scoreValueText != null)
            {
                scoreValueText.text = currentScore.ToString();
            }

            _revealAt = entrance + (currentScore > 0 ? countDuration : 0f);
            _clock = 0f;
        }

        /// <summary>Jump straight to the end of the entrance choreography (verification captures, tests).</summary>
        public void SnapAnimationsToRest()
        {
            if (panelAnimator != null) panelAnimator.SnapToVisible();
            ShowFinalState(_score);
        }

        private void ShowFinalState(int currentScore)
        {
            _clock = -1f;
            if (scoreCountUp != null) scoreCountUp.SetImmediate(currentScore);
            else if (scoreValueText != null) scoreValueText.text = currentScore.ToString();
            if (medalBadge != null) medalBadge.SetMedal(_medal, false);
            if (newBestBadgeRoot != null) newBestBadgeRoot.SetActive(_isNewBest);
            if (newBestBadgeRect != null) newBestBadgeRect.localScale = Vector3.one;
        }

        private void HideMedalUntilReveal()
        {
            if (medalBadge == null) return;
            Transform medal = medalBadge.transform.Find("Medal");
            if (medal != null) medal.localScale = Vector3.zero;
        }

        public void Hide()
        {
            _clock = -1f;
            if (celebration != null) celebration.Clear();
            if (panelRoot != null) panelRoot.SetActive(false);
        }

        public void ShowShareFeedback(string feedbackLabel)
        {
            if (shareButton == null || string.IsNullOrEmpty(feedbackLabel)) return;
            shareButton.SetLabel(feedbackLabel);
            _shareFeedbackTimer = 1.6f;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            if (_shareFeedbackTimer > 0f)
            {
                _shareFeedbackTimer -= dt;
                if (_shareFeedbackTimer <= 0f && shareButton != null) shareButton.SetLabel("SHARE");
            }

            if (!Application.isPlaying) return;

            if (_clock >= 0f)
            {
                _clock += dt;
                if (!_revealed && _clock >= _revealAt)
                {
                    _revealed = true;
                    if (medalBadge != null) medalBadge.SetMedal(_medal, true);
                    if (_isNewBest)
                    {
                        if (newBestBadgeRoot != null) newBestBadgeRoot.SetActive(true);
                        _badgePop = 0f;
                        if (celebration != null && newBestBadgeRect != null)
                        {
                            RectTransform burstRect = celebration.GetComponent<RectTransform>();
                            Vector2 origin = burstRect != null
                                ? (Vector2)burstRect.InverseTransformPoint(newBestBadgeRect.position)
                                : Vector2.zero;
                            celebration.Burst(origin, 30);
                        }
                    }
                }
            }

            if (newBestBadgeRect != null && _isNewBest && newBestBadgeRoot != null && newBestBadgeRoot.activeSelf)
            {
                if (_badgePop >= 0f && _badgePop < 0.4f)
                {
                    _badgePop += dt;
                    float p = Mathf.Clamp01(_badgePop / 0.4f);
                    const float c1 = 2.2f;
                    const float c3 = c1 + 1f;
                    float q = p - 1f;
                    newBestBadgeRect.localScale = Vector3.one * Mathf.LerpUnclamped(0.2f, 1f, 1f + c3 * q * q * q + c1 * q * q);
                }
                else
                {
                    newBestBadgeRect.localScale = Vector3.one * (1f + 0.035f * Mathf.Sin(Time.unscaledTime * 4f));
                }
            }
        }

        private void HandleRestart() => OnRestartClicked?.Invoke();
        private void HandleHome() => OnHomeClicked?.Invoke();
        private void HandleShare() => OnShareClicked?.Invoke();
    }
}
