using TMPro;
using UnityEngine;

namespace AmazingBricks
{
    /// <summary>Counts a TMP number up from zero with ease-out and a settle pop. Unscaled time.</summary>
    [RequireComponent(typeof(TMP_Text))]
    public class ScoreCountUp : MonoBehaviour
    {
        [SerializeField] private float popScale = 1.12f;

        private TMP_Text _text;
        private int _target;
        private float _delay;
        private float _duration;
        private float _elapsed;
        private bool _running;
        private float _popTimer;
        private int _lastShown = -1;

        public bool IsRunning => _running;
        public bool IsFinished => !_running;
        public event System.Action<int> Ticked;
        public event System.Action Completed;

        private TMP_Text Text => _text != null ? _text : (_text = GetComponent<TMP_Text>());

        public void Play(int target, float duration, float delay)
        {
            _target = Mathf.Max(0, target);
            _duration = Mathf.Max(0.01f, duration);
            _delay = Mathf.Max(0f, delay);
            _elapsed = 0f;
            _lastShown = -1;

            if (!Application.isPlaying || _target == 0)
            {
                SetImmediate(_target);
                Completed?.Invoke();
                return;
            }

            Text.text = "0";
            _running = true;
        }

        public void SetImmediate(int value)
        {
            _running = false;
            _popTimer = 0f;
            Text.text = value.ToString();
            transform.localScale = Vector3.one;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            if (_running)
            {
                if (_delay > 0f)
                {
                    _delay -= dt;
                }
                else
                {
                    _elapsed += dt;
                    float t = Mathf.Clamp01(_elapsed / _duration);
                    float eased = 1f - Mathf.Pow(1f - t, 3f);
                    int shown = Mathf.RoundToInt(eased * _target);
                    if (shown != _lastShown)
                    {
                        _lastShown = shown;
                        Text.text = shown.ToString();
                        Ticked?.Invoke(shown);
                    }

                    if (t >= 1f)
                    {
                        _running = false;
                        _popTimer = 0.24f;
                        Completed?.Invoke();
                    }
                }
            }

            if (_popTimer > 0f)
            {
                _popTimer = Mathf.Max(0f, _popTimer - dt);
                float s = Mathf.Lerp(1f, popScale, Mathf.Sin(_popTimer / 0.24f * Mathf.PI));
                transform.localScale = Vector3.one * s;
            }
        }
    }
}
