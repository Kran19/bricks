using UnityEngine;

namespace AmazingBricks
{
    /// <summary>
    /// Screen transition: optional hold delay, CanvasGroup fade-in and staggered slide/scale entrance
    /// (ease-out-back). Input is blocked until the panel is visible. Unscaled time.
    /// </summary>
    public class UIPanelAnimator : MonoBehaviour
    {
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private RectTransform[] animatedElements;
        [SerializeField] private float startDelay;
        [SerializeField] private float fadeDuration = 0.24f;
        [SerializeField] private float staggerDelay = 0.06f;
        [SerializeField] private float elementDuration = 0.36f;
        [SerializeField] private float slideOffsetY = -36f;
        [SerializeField] private float startScale = 0.92f;

        private Vector2[] _basePositions;
        private bool _positionsCached;
        private float _elapsed;
        private bool _animating;

        public bool IsAnimating => _animating;
        public float TotalDuration => startDelay + Mathf.Max(fadeDuration, (animatedElements != null ? animatedElements.Length - 1 : 0) * staggerDelay + elementDuration);

        public void Configure(CanvasGroup group, RectTransform[] elements, float delay = 0f, float slideY = -36f, float scaleFrom = 0.92f)
        {
            canvasGroup = group;
            animatedElements = elements;
            startDelay = delay;
            slideOffsetY = slideY;
            startScale = scaleFrom;
            _positionsCached = false;
            CachePositions();
        }

        public void ConfigureTiming(float fade, float stagger, float duration)
        {
            fadeDuration = fade;
            staggerDelay = stagger;
            elementDuration = duration;
        }

        private void Awake()
        {
            CachePositions();
        }

        private void OnEnable()
        {
            CachePositions();
            if (Application.isPlaying)
            {
                PlayEntrance();
            }
            else
            {
                SnapToVisible();
            }
        }

        private void CachePositions()
        {
            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
            }

            if (_positionsCached || animatedElements == null)
            {
                return;
            }

            _basePositions = new Vector2[animatedElements.Length];
            for (int i = 0; i < animatedElements.Length; i++)
            {
                if (animatedElements[i] != null)
                {
                    _basePositions[i] = animatedElements[i].anchoredPosition;
                }
            }

            _positionsCached = true;
        }

        public void PlayEntrance()
        {
            CachePositions();
            if (!Application.isPlaying)
            {
                SnapToVisible();
                return;
            }

            _elapsed = 0f;
            _animating = true;
            SetInteractive(false);
            ApplyProgress(0f);
        }

        public void SnapToVisible()
        {
            CachePositions();
            _animating = false;
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
            }

            SetInteractive(true);

            if (animatedElements != null && _basePositions != null)
            {
                for (int i = 0; i < animatedElements.Length; i++)
                {
                    if (animatedElements[i] != null)
                    {
                        animatedElements[i].anchoredPosition = _basePositions[i];
                        animatedElements[i].localScale = Vector3.one;
                    }
                }
            }
        }

        private void SetInteractive(bool interactive)
        {
            if (canvasGroup == null) return;
            canvasGroup.interactable = interactive;
            canvasGroup.blocksRaycasts = interactive;
        }

        private void Update()
        {
            if (!_animating || !Application.isPlaying)
            {
                return;
            }

            _elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            ApplyProgress(_elapsed - startDelay);
        }

        private void ApplyProgress(float t)
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = t <= 0f ? 0f : (fadeDuration > 0.001f ? Mathf.Clamp01(t / fadeDuration) : 1f);
            }

            if (t > fadeDuration * 0.5f && canvasGroup != null && !canvasGroup.blocksRaycasts)
            {
                SetInteractive(true);
            }

            bool allDone = t >= fadeDuration;

            if (animatedElements != null && _basePositions != null)
            {
                for (int i = 0; i < animatedElements.Length; i++)
                {
                    RectTransform rect = animatedElements[i];
                    if (rect == null) continue;

                    float localT = elementDuration > 0.001f ? Mathf.Clamp01((t - i * staggerDelay) / elementDuration) : 1f;
                    if (localT < 1f) allDone = false;

                    rect.anchoredPosition = _basePositions[i] + new Vector2(0f, slideOffsetY * (1f - EaseOutCubic(localT)));
                    rect.localScale = Vector3.one * Mathf.LerpUnclamped(startScale, 1f, EaseOutBack(localT));
                }
            }

            if (allDone)
            {
                SnapToVisible();
            }
        }

        private static float EaseOutCubic(float x)
        {
            float inv = 1f - x;
            return 1f - inv * inv * inv;
        }

        private static float EaseOutBack(float x)
        {
            const float c1 = 1.45f;
            const float c3 = c1 + 1f;
            float p = x - 1f;
            return 1f + c3 * p * p * p + c1 * p * p;
        }
    }
}
