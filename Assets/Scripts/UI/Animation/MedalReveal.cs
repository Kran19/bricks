using UnityEngine;
using UnityEngine.UI;

namespace AmazingBricks
{
    /// <summary>
    /// Achievement reveal: the medal drops in with an overshoot and slight twist, a shine band sweeps
    /// across it (masked to the medal silhouette) and sparkles twinkle. Unscaled time.
    /// </summary>
    public class MedalReveal : MonoBehaviour
    {
        [SerializeField] private RectTransform medalRect;
        [SerializeField] private RectTransform shineRect;
        [SerializeField] private Image[] sparkles;
        [SerializeField] private float duration = 0.55f;
        [SerializeField] private float shineDuration = 0.7f;

        private float _timer = -1f;
        private float _delay;
        private float _shineX0 = -220f;
        private float _shineX1 = 220f;

        public void Configure(RectTransform medal, RectTransform shine, Image[] sparkleImages)
        {
            medalRect = medal;
            shineRect = shine;
            sparkles = sparkleImages;
            SnapToRest();
        }

        public void Play(float delay)
        {
            if (!Application.isPlaying)
            {
                SnapToRest();
                return;
            }

            _delay = Mathf.Max(0f, delay);
            _timer = 0f;
            Apply(0f);
        }

        public void SnapToRest()
        {
            _timer = -1f;
            if (medalRect != null)
            {
                medalRect.localScale = Vector3.one;
                medalRect.localRotation = Quaternion.identity;
            }

            if (shineRect != null)
            {
                shineRect.gameObject.SetActive(false);
            }

            if (sparkles != null)
            {
                foreach (Image s in sparkles)
                {
                    if (s == null) continue;
                    s.rectTransform.localScale = Vector3.one;
                    Color c = s.color;
                    c.a = 1f;
                    s.color = c;
                }
            }
        }

        private void Update()
        {
            if (_timer < 0f)
            {
                return;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (_delay > 0f)
            {
                _delay -= dt;
                Apply(0f);
                return;
            }

            _timer += dt;
            Apply(_timer);

            if (_timer >= duration + shineDuration + 0.4f)
            {
                SnapToRest();
            }
        }

        private void Apply(float t)
        {
            if (medalRect != null)
            {
                float p = Mathf.Clamp01(t / duration);
                const float c1 = 1.9f;
                const float c3 = c1 + 1f;
                float q = p - 1f;
                float eased = p <= 0f ? 0f : 1f + c3 * q * q * q + c1 * q * q;
                medalRect.localScale = Vector3.one * Mathf.LerpUnclamped(0.3f, 1f, eased);
                medalRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.LerpUnclamped(-14f, 0f, eased));
            }

            if (shineRect != null)
            {
                float s = (t - duration * 0.6f) / shineDuration;
                bool active = s > 0f && s < 1f;
                shineRect.gameObject.SetActive(active);
                if (active)
                {
                    float e = s * s * (3f - 2f * s);
                    shineRect.anchoredPosition = new Vector2(Mathf.Lerp(_shineX0, _shineX1, e), 0f);
                }
            }

            if (sparkles != null)
            {
                for (int i = 0; i < sparkles.Length; i++)
                {
                    Image sp = sparkles[i];
                    if (sp == null) continue;
                    float local = Mathf.Clamp01((t - duration * 0.7f - i * 0.12f) / 0.5f);
                    float tw = Mathf.Sin(local * Mathf.PI);
                    sp.rectTransform.localScale = Vector3.one * (local <= 0f ? 0f : Mathf.Lerp(0.2f, 1f, tw + (local >= 1f ? 1f : 0f)));
                    Color c = sp.color;
                    c.a = local <= 0f ? 0f : (local >= 1f ? 1f : Mathf.Max(0.35f, tw));
                    sp.color = c;
                }
            }
        }
    }
}
