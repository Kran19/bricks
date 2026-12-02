using UnityEngine;

namespace AmazingBricks
{
    /// <summary>
    /// Zero-allocation obstacle behavior controller supporting smooth horizontal drift (Lv 11+),
    /// telegraphed disappearing/blinking bricks (Lv 35+), smooth rotation (Lv 45+), and Master
    /// dual-harmonic dynamic timing (Lv 101+). Every behavior stays strictly inside its validated envelope.
    /// </summary>
    public class ObstacleMovement : MonoBehaviour
    {
        private const float TelegraphSeconds = 0.45f;
        private const float GhostAlpha = 0.16f;

        private SpriteRenderer _renderer;
        private BoxCollider2D _collider;

        private Vector3 _originLocalPosition;
        private float _driftSpeed;
        private float _driftAmplitude;
        private float _phaseOffset;
        private float _minLocalX;
        private float _maxLocalX;
        private bool _movementEnabled;
        private bool _dynamicTiming;

        private float _blinkPeriod;
        private float _blinkDutyCycle;
        private float _blinkPhase;
        private bool _blinkEnabled;

        private float _rotationSpeedDeg;
        private bool _rotationEnabled;
        private float _currentAngle;

        public bool IsMoving => _movementEnabled && _driftSpeed > 0.001f && _driftAmplitude > 0.001f;
        public bool IsDisappearing => _blinkEnabled;
        public bool IsRotating => _rotationEnabled;
        public bool IsSolid => _collider == null || _collider.enabled;

        private void Awake()
        {
            _renderer = GetComponent<SpriteRenderer>();
            _collider = GetComponent<BoxCollider2D>();
        }

        public void ConfigureDrift(
            Vector3 originLocalPosition,
            float driftSpeed,
            float driftAmplitude,
            float phaseOffset,
            float minLocalX,
            float maxLocalX)
        {
            ConfigureBehaviors(originLocalPosition, driftSpeed, driftAmplitude, phaseOffset, minLocalX, maxLocalX,
                0f, 0.6f, 0f, 0f, false);
        }

        public void ConfigureBehaviors(
            Vector3 originLocalPosition,
            float driftSpeed,
            float driftAmplitude,
            float phaseOffset,
            float minLocalX,
            float maxLocalX,
            float blinkPeriod,
            float blinkDutyCycle,
            float blinkPhase,
            float rotationSpeedDeg,
            bool dynamicTiming)
        {
            if (_renderer == null) _renderer = GetComponent<SpriteRenderer>();
            if (_collider == null) _collider = GetComponent<BoxCollider2D>();

            _originLocalPosition = originLocalPosition;
            _driftSpeed = Mathf.Max(0f, driftSpeed);
            _driftAmplitude = Mathf.Max(0f, driftAmplitude);
            _phaseOffset = phaseOffset;
            _minLocalX = minLocalX;
            _maxLocalX = maxLocalX;
            _dynamicTiming = dynamicTiming;
            _movementEnabled = _driftSpeed > 0.001f && _driftAmplitude > 0.001f;

            _blinkPeriod = Mathf.Max(0f, blinkPeriod);
            _blinkDutyCycle = Mathf.Clamp(blinkDutyCycle, 0.35f, 0.85f);
            _blinkPhase = blinkPhase;
            _blinkEnabled = _blinkPeriod > 0.5f;

            _rotationSpeedDeg = rotationSpeedDeg;
            _rotationEnabled = Mathf.Abs(_rotationSpeedDeg) > 0.5f;
            _currentAngle = 0f;

            transform.localPosition = _originLocalPosition;
            transform.localRotation = Quaternion.identity;
            RestoreSolidVisual();
        }

        /// <summary>Freezes movement, rotation, and blinking in place on Game Over without altering visuals.</summary>
        public void FreezeInPlace()
        {
            _movementEnabled = false;
            _blinkEnabled = false;
            _rotationEnabled = false;
        }

        public void StopAndReset()
        {
            _movementEnabled = false;
            _blinkEnabled = false;
            _rotationEnabled = false;
            _dynamicTiming = false;
            _driftSpeed = 0f;
            _driftAmplitude = 0f;
            _blinkPeriod = 0f;
            _rotationSpeedDeg = 0f;
            _currentAngle = 0f;
            transform.localRotation = Quaternion.identity;
            RestoreSolidVisual();
        }

        private void RestoreSolidVisual()
        {
            if (_collider != null) _collider.enabled = true;
            if (_renderer != null)
            {
                Color c = _renderer.color;
                if (c.a < 0.999f)
                {
                    c.a = 1f;
                    _renderer.color = c;
                }
            }
        }

        private void Update()
        {
            if (!_movementEnabled && !_blinkEnabled && !_rotationEnabled) return;

            float t = Time.time;

            if (_movementEnabled)
            {
                float wave;
                if (_dynamicTiming)
                {
                    // Smooth dual-harmonic wave normalized to [-1, 1] for dynamic Master patterns.
                    wave = (Mathf.Sin(t * _driftSpeed + _phaseOffset)
                          + 0.25f * Mathf.Sin(t * _driftSpeed * 1.65f + _phaseOffset * 1.3f)) / 1.25f;
                }
                else
                {
                    wave = Mathf.Sin(t * _driftSpeed + _phaseOffset);
                }

                float nextX = Mathf.Clamp(_originLocalPosition.x + wave * _driftAmplitude, _minLocalX, _maxLocalX);
                transform.localPosition = new Vector3(nextX, _originLocalPosition.y, _originLocalPosition.z);
            }

            if (_rotationEnabled)
            {
                _currentAngle = (_currentAngle + _rotationSpeedDeg * Time.deltaTime) % 360f;
                transform.localRotation = Quaternion.Euler(0f, 0f, _currentAngle);
            }

            if (_blinkEnabled)
            {
                UpdateDisappearing(t);
            }
        }

        private void UpdateDisappearing(float t)
        {
            float cycleTime = Mathf.Repeat(t + _blinkPhase, _blinkPeriod);
            float solidDuration = _blinkPeriod * _blinkDutyCycle;
            bool solid = cycleTime < solidDuration;

            if (_collider != null && _collider.enabled != solid)
            {
                _collider.enabled = solid;
            }

            if (_renderer == null) return;

            float alpha;
            if (solid)
            {
                float timeUntilFade = solidDuration - cycleTime;
                if (timeUntilFade < TelegraphSeconds)
                {
                    // Clear visual pulse warning before the brick fades out.
                    alpha = Mathf.Lerp(0.55f, 0.95f, 0.5f + 0.5f * Mathf.Sin(timeUntilFade * 24f));
                }
                else
                {
                    alpha = 1f;
                }
            }
            else
            {
                float timeUntilSolid = _blinkPeriod - cycleTime;
                if (timeUntilSolid < TelegraphSeconds)
                {
                    // Clear visual telegraph warning before collision turns back on.
                    float ramp = 1f - (timeUntilSolid / TelegraphSeconds);
                    alpha = Mathf.Lerp(GhostAlpha, 0.65f, ramp) * (0.85f + 0.15f * Mathf.Sin(timeUntilSolid * 28f));
                }
                else
                {
                    alpha = GhostAlpha;
                }
            }

            Color c = _renderer.color;
            if (!Mathf.Approximately(c.a, alpha))
            {
                c.a = alpha;
                _renderer.color = c;
            }
        }
    }
}
