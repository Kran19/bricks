using UnityEngine;

namespace AmazingBricks
{
    /// <summary>
    /// Decoupled obstacle motion controller for <see cref="BrickObstacle"/>: smooth horizontal oscillation
    /// inside validated bounds, telegraphed disappearing/blinking, smooth rotation, and dual-harmonic
    /// dynamic timing for high-level play. Zero per-frame allocations.
    /// </summary>
    public class BrickMovement : MonoBehaviour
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
        private float _elapsed;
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

        public void Configure(
            Vector3 originLocalPosition,
            float driftSpeed,
            float driftAmplitude,
            float phaseOffset,
            float minLocalX,
            float maxLocalX,
            float blinkPeriod = 0f,
            float blinkDutyCycle = 0.58f,
            float blinkPhase = 0f,
            float rotationSpeedDeg = 0f,
            bool dynamicTiming = false)
        {
            if (_renderer == null) _renderer = GetComponent<SpriteRenderer>();
            if (_collider == null) _collider = GetComponent<BoxCollider2D>();

            _originLocalPosition = originLocalPosition;
            _driftSpeed = Mathf.Max(0f, driftSpeed);
            _driftAmplitude = Mathf.Max(0f, driftAmplitude);
            _phaseOffset = phaseOffset;
            _minLocalX = minLocalX;
            _maxLocalX = maxLocalX;
            _elapsed = 0f;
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

        /// <summary>Freezes motion, rotation, and blinking in place on collision/Game Over.</summary>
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
            _elapsed = 0f;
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

            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _elapsed += dt;
            float t = _elapsed;
            if (_movementEnabled)
            {
                float wave = _dynamicTiming
                    ? (Mathf.Sin(t * _driftSpeed + _phaseOffset) + 0.25f * Mathf.Sin(t * _driftSpeed * 1.65f + _phaseOffset * 1.3f)) / 1.25f
                    : Mathf.Sin(t * _driftSpeed + _phaseOffset);

                float nextX = Mathf.Clamp(_originLocalPosition.x + wave * _driftAmplitude, _minLocalX, _maxLocalX);
                transform.localPosition = new Vector3(nextX, _originLocalPosition.y, _originLocalPosition.z);
            }

            if (_rotationEnabled)
            {
                _currentAngle = (_currentAngle + _rotationSpeedDeg * dt) % 360f;
                transform.localRotation = Quaternion.Euler(0f, 0f, _currentAngle);
            }

            if (_blinkEnabled)
            {
                UpdateBlink(t);
            }
        }

        private void UpdateBlink(float t)
        {
            float cycleTime = Mathf.Repeat(t + _blinkPhase, _blinkPeriod);
            float solidDuration = _blinkPeriod * _blinkDutyCycle;
            bool solid = cycleTime < solidDuration;

            if (_collider != null && _collider.enabled != solid) _collider.enabled = solid;
            if (_renderer == null) return;

            float alpha;
            if (solid)
            {
                float untilFade = solidDuration - cycleTime;
                alpha = untilFade < TelegraphSeconds
                    ? Mathf.Lerp(0.55f, 0.95f, 0.5f + 0.5f * Mathf.Sin(untilFade * 24f))
                    : 1f;
            }
            else
            {
                float untilSolid = _blinkPeriod - cycleTime;
                if (untilSolid < TelegraphSeconds)
                {
                    float ramp = 1f - (untilSolid / TelegraphSeconds);
                    alpha = Mathf.Lerp(GhostAlpha, 0.65f, ramp) * (0.85f + 0.15f * Mathf.Sin(untilSolid * 28f));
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
