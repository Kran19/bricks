using UnityEngine;
using UnityEngine.UI;

namespace AmazingBricks
{
    /// <summary>
    /// Tutorial jump illustration: a ghost diamond travels along the left arc, pauses, then the right
    /// arc, lighting up the trajectory dots it passes. Unscaled time.
    /// </summary>
    public class TrajectoryDotsAnimator : MonoBehaviour
    {
        [SerializeField] private Image[] leftDots;
        [SerializeField] private Image[] rightDots;
        [SerializeField] private RectTransform traveler;
        [SerializeField] private Image travelerImage;
        [SerializeField] private float travelDuration = 0.85f;
        [SerializeField] private float pauseDuration = 0.45f;
        [SerializeField] private float baseAlpha = 0.32f;

        private float _clock;

        public void Configure(Image[] left, Image[] right, RectTransform travelerRect, Image travelerGraphic)
        {
            leftDots = left;
            rightDots = right;
            traveler = travelerRect;
            travelerImage = travelerGraphic;
            ResetVisuals();
        }

        private void OnEnable()
        {
            _clock = 0f;
            ResetVisuals();
        }

        private void ResetVisuals()
        {
            SetDots(leftDots, -1f);
            SetDots(rightDots, -1f);
            if (traveler != null) traveler.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            _clock += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float leg = travelDuration + pauseDuration;
            float cycle = leg * 2f;
            float t = _clock % cycle;
            bool leftLeg = t < leg;
            float local = leftLeg ? t : t - leg;
            float progress = Mathf.Clamp01(local / travelDuration);
            bool travelling = local < travelDuration;

            Image[] active = leftLeg ? leftDots : rightDots;
            Image[] idle = leftLeg ? rightDots : leftDots;
            SetDots(idle, -1f);
            SetDots(active, travelling ? progress : 1.5f);

            if (traveler != null && active != null && active.Length > 1)
            {
                traveler.gameObject.SetActive(travelling);
                if (travelling)
                {
                    float f = progress * (active.Length - 1);
                    int i0 = Mathf.Clamp(Mathf.FloorToInt(f), 0, active.Length - 2);
                    Vector2 a = active[i0].rectTransform.anchoredPosition;
                    Vector2 b = active[i0 + 1].rectTransform.anchoredPosition;
                    traveler.anchoredPosition = Vector2.Lerp(a, b, f - i0);
                    traveler.localRotation = Quaternion.Euler(0f, 0f, (leftLeg ? 1f : -1f) * progress * 90f);
                    if (travelerImage != null)
                    {
                        Color c = travelerImage.color;
                        c.a = Mathf.Sin(progress * Mathf.PI) * 0.9f + 0.1f;
                        travelerImage.color = c;
                    }
                }
            }
        }

        private void SetDots(Image[] dots, float progress)
        {
            if (dots == null) return;
            for (int i = 0; i < dots.Length; i++)
            {
                if (dots[i] == null) continue;
                float pos = dots.Length > 1 ? (float)i / (dots.Length - 1) : 0f;
                float a = baseAlpha;
                float scale = 1f;
                if (progress >= 0f)
                {
                    if (progress > 1f)
                    {
                        a = Mathf.Lerp(baseAlpha, 1f, 0.55f);
                    }
                    else if (pos <= progress)
                    {
                        float near = 1f - Mathf.Clamp01((progress - pos) * 4f);
                        a = Mathf.Lerp(0.6f, 1f, near);
                        scale = 1f + 0.45f * near;
                    }
                }

                Color c = dots[i].color;
                c.a = a;
                dots[i].color = c;
                dots[i].rectTransform.localScale = Vector3.one * scale;
            }
        }
    }
}
