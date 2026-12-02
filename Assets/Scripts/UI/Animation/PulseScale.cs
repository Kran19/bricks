using UnityEngine;

namespace AmazingBricks
{
    /// <summary>Generic idle pulse / bob / nudge for instructional elements. Unscaled time.</summary>
    public class PulseScale : MonoBehaviour
    {
        [SerializeField] private float scaleAmplitude = 0.05f;
        [SerializeField] private Vector2 offsetAmplitude = Vector2.zero;
        [SerializeField] private float speed = 3.2f;
        [SerializeField] private float phase;

        private RectTransform _rect;
        private Vector2 _basePos;
        private bool _cached;

        public void Configure(float scaleAmp, Vector2 offsetAmp, float pulseSpeed, float pulsePhase = 0f)
        {
            scaleAmplitude = scaleAmp;
            offsetAmplitude = offsetAmp;
            speed = pulseSpeed;
            phase = pulsePhase;
        }

        private void OnEnable()
        {
            _rect = GetComponent<RectTransform>();
            if (!_cached && _rect != null)
            {
                _basePos = _rect.anchoredPosition;
                _cached = true;
            }
        }

        private void OnDisable()
        {
            if (_rect != null && _cached)
            {
                _rect.anchoredPosition = _basePos;
                _rect.localScale = Vector3.one;
            }
        }

        private void Update()
        {
            if (!Application.isPlaying || _rect == null) return;
            float s = Mathf.Sin(Time.unscaledTime * speed + phase);
            _rect.localScale = Vector3.one * (1f + scaleAmplitude * s);
            _rect.anchoredPosition = _basePos + offsetAmplitude * s;
        }
    }
}
