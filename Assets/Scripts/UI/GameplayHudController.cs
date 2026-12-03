using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AmazingBricks
{
    /// <summary>
    /// Minimal gameplay HUD: hero score (pop on every point), BEST chip that turns gold on a new
    /// record, a pause button and a transient difficulty toast. Gameplay always stays the focus.
    /// </summary>
    public class GameplayHudController : MonoBehaviour
    {
        [SerializeField] private UIThemeConfig theme;
        [SerializeField] private GameObject hudRoot;

        [Header("Score")]
        [SerializeField] private RectTransform scoreRect;
        [SerializeField] private TMP_Text scoreText;

        [Header("Best Chip")]
        [SerializeField] private GameObject bestChipRoot;
        [SerializeField] private RectTransform bestChipRect;
        [SerializeField] private Image bestChipBackground;
        [SerializeField] private TMP_Text bestChipText;
        [SerializeField] private Image bestChipIcon;

        [Header("Pause")]
        [SerializeField] private Button pauseButton;

        [Header("Toast")]
        [SerializeField] private CanvasGroup toastGroup;
        [SerializeField] private RectTransform toastRect;
        [SerializeField] private TMP_Text toastText;

        private float _scorePopTimer;
        private float _bestPopTimer;
        private float _toastTimer;
        private int _lastScore = -1;
        private bool _wasNewBest;
        private Vector2 _scoreBasePos;
        private bool _scoreBaseCached;

        public event Action OnPauseClicked;

        public bool IsVisible => hudRoot != null && hudRoot.activeSelf;

        public void ConfigureReferences(
            UIThemeConfig themeConfig,
            GameObject root,
            RectTransform scoreRectTransform,
            TMP_Text score,
            GameObject bestRoot,
            RectTransform bestRect,
            Image bestBg,
            TMP_Text bestLabel,
            Image bestIcon,
            Button pause,
            CanvasGroup toast,
            RectTransform toastRectTransform,
            TMP_Text toastLabel)
        {
            if (pauseButton != null) pauseButton.onClick.RemoveListener(HandlePause);
            theme = themeConfig;
            hudRoot = root;
            scoreRect = scoreRectTransform;
            scoreText = score;
            bestChipRoot = bestRoot;
            bestChipRect = bestRect;
            bestChipBackground = bestBg;
            bestChipText = bestLabel;
            bestChipIcon = bestIcon;
            pauseButton = pause;
            toastGroup = toast;
            toastRect = toastRectTransform;
            toastText = toastLabel;
            if (pauseButton != null) pauseButton.onClick.AddListener(HandlePause);
        }

        private void Awake()
        {
            if (pauseButton != null)
            {
                pauseButton.onClick.RemoveListener(HandlePause);
                pauseButton.onClick.AddListener(HandlePause);
            }

            if (scoreRect != null)
            {
                _scoreBasePos = scoreRect.anchoredPosition;
                _scoreBaseCached = true;
            }
        }

        private void OnDestroy()
        {
            if (pauseButton != null) pauseButton.onClick.RemoveListener(HandlePause);
        }

        private void HandlePause() => OnPauseClicked?.Invoke();

        public void SetVisible(bool visible)
        {
            if (hudRoot != null) hudRoot.SetActive(visible);
            if (!visible)
            {
                _scorePopTimer = 0f;
                _bestPopTimer = 0f;
                _toastTimer = 0f;
                _hintTarget = 0f;
                CurrentHint = null;
                if (hintGroup != null) hintGroup.alpha = 0f;
                if (toastGroup != null) toastGroup.alpha = 0f;
                if (scoreRect != null) scoreRect.localScale = Vector3.one;
                if (bestChipRect != null) bestChipRect.localScale = Vector3.one;
            }
        }

        public void SetPauseAvailable(bool available)
        {
            if (pauseButton == null) return;
            pauseButton.interactable = available;
            CanvasGroup cg = pauseButton.GetComponent<CanvasGroup>();
            if (cg != null) cg.alpha = available ? 1f : 0f;
        }

        public void UpdateDisplay(int score, int bestScore, bool isNewBest)
        {
            UIThemeConfig t = theme != null ? theme : UIThemeConfig.Active;

            // SetText with numeric args avoids per-update string allocations.
            if (scoreText != null) scoreText.SetText("{0}", score);

            if (score > _lastScore && _lastScore >= 0 && score > 0 && Application.isPlaying)
            {
                _scorePopTimer = t != null ? t.motion.scorePop : 0.22f;
            }
            _lastScore = score;

            if (bestChipRoot != null)
            {
                bool showChip = bestScore > 0 || isNewBest;
                if (bestChipRoot.activeSelf != showChip) bestChipRoot.SetActive(showChip);
            }

            if (bestChipText != null)
            {
                if (isNewBest) bestChipText.SetText("NEW BEST {0}", bestScore);
                else bestChipText.SetText("BEST {0}", bestScore);
                if (t != null) bestChipText.color = isNewBest ? t.GetColor(ColorToken.TextOnAction) : t.GetColor(ColorToken.TextSecondary);
            }

            if (bestChipBackground != null && t != null)
            {
                bestChipBackground.color = isNewBest ? t.GetColor(ColorToken.Reward) : t.GetColor(ColorToken.Surface, 0.98f);
            }

            if (bestChipIcon != null && t != null)
            {
                bestChipIcon.color = isNewBest ? t.GetColor(ColorToken.TextOnAction) : t.GetColor(ColorToken.Reward);
            }

            if (isNewBest && !_wasNewBest && Application.isPlaying)
            {
                _bestPopTimer = 0.32f;
            }
            _wasNewBest = isNewBest;
        }

        public void ResetRunState(int bestScore)
        {
            _lastScore = 0;
            _wasNewBest = false;
            _scorePopTimer = 0f;
            _bestPopTimer = 0f;
            UpdateDisplay(0, bestScore, false);
        }

        public void ShowToast(string message)
        {
            if (toastGroup == null || toastText == null) return;
            toastText.text = message;
            _toastTimer = Application.isPlaying ? 1.8f : 0f;
            toastGroup.alpha = Application.isPlaying ? 0f : 1f;
            LastToast = message;
        }

        [Header("Coach hint")]
        [SerializeField] private CanvasGroup hintGroup;
        [SerializeField] private TMP_Text hintText;
        private float _hintTarget;

        public string LastToast { get; private set; }
        public string CurrentHint { get; private set; }
        public bool IsHintVisible => _hintTarget > 0.5f;

        public void ConfigureHint(CanvasGroup group, TMP_Text label)
        {
            hintGroup = group;
            hintText = label;
            if (hintGroup != null) hintGroup.alpha = 0f;
        }

        /// <summary>Persistent coaching hint for the first-play tutorial (fades in, stays until hidden).</summary>
        public void ShowHint(string message)
        {
            CurrentHint = message;
            _hintTarget = 1f;
            if (hintText != null) hintText.text = message;
            if (hintGroup != null && !Application.isPlaying) hintGroup.alpha = 1f;
        }

        public void HideHint()
        {
            CurrentHint = null;
            _hintTarget = 0f;
            if (hintGroup != null && !Application.isPlaying) hintGroup.alpha = 0f;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            if (hintGroup != null && !Mathf.Approximately(hintGroup.alpha, _hintTarget))
            {
                hintGroup.alpha = Mathf.MoveTowards(hintGroup.alpha, _hintTarget, dt / 0.2f);
            }

            if (scoreRect != null)
            {
                if (_scorePopTimer > 0f)
                {
                    _scorePopTimer = Mathf.Max(0f, _scorePopTimer - dt);
                    float k = Mathf.Sin(_scorePopTimer / 0.22f * Mathf.PI);
                    scoreRect.localScale = Vector3.one * (1f + 0.16f * k);
                    if (_scoreBaseCached) scoreRect.anchoredPosition = _scoreBasePos + new Vector2(0f, 10f * k);
                }
                else if (scoreRect.localScale != Vector3.one)
                {
                    scoreRect.localScale = Vector3.one;
                    if (_scoreBaseCached) scoreRect.anchoredPosition = _scoreBasePos;
                }
            }

            if (bestChipRect != null)
            {
                if (_bestPopTimer > 0f)
                {
                    _bestPopTimer = Mathf.Max(0f, _bestPopTimer - dt);
                    bestChipRect.localScale = Vector3.one * (1f + 0.18f * Mathf.Sin(_bestPopTimer / 0.32f * Mathf.PI));
                }
                else if (bestChipRect.localScale != Vector3.one)
                {
                    bestChipRect.localScale = Vector3.one;
                }
            }

            if (_toastTimer > 0f && toastGroup != null)
            {
                _toastTimer = Mathf.Max(0f, _toastTimer - dt);
                float elapsed = 1.8f - _toastTimer;
                float a = Mathf.Clamp01(elapsed / 0.2f) * Mathf.Clamp01(_toastTimer / 0.35f);
                toastGroup.alpha = a;
                if (toastRect != null) toastRect.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, Mathf.Clamp01(elapsed / 0.2f));
            }
        }
    }
}
