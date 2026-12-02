using UnityEngine;

namespace AmazingBricks
{
    /// <summary>
    /// Zero-allocation, frame-rate-independent obstacle behavior controller supporting smooth horizontal drift,
    /// telegraphed disappearing/blinking, smooth rotation, and dual-harmonic Master timing.
    /// Uses Kinematic Rigidbody2D.MovePosition in FixedUpdate (with Interpolate) when a kinematic body is attached
    /// so moving colliders never rebuild Box2D static trees on Android and stay 100% collision-reliable.
    /// </summary>
    public class ObstacleMovement : MonoBehaviour
    {
        private const float TelegraphSeconds = 0.45f;
        private const float GhostAlpha = 0.16f;

        private SpriteRenderer _renderer;
        private BoxCollider2D _collider;
        private Rigidbody2D _rb;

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

        private bool UseKinematicBody => _rb != null && _rb.bodyType == RigidbodyType2D.Kinematic;

        private void Awake()
        {
            CacheComponents();
        }

        private void CacheComponents()
        {
            if (_renderer == null) _renderer = GetComponent<SpriteRenderer>();
            if (_collider == null) _collider = GetComponent<BoxCollider2D>();
            if (_rb == null) _rb = GetComponent<Rigidbody2D>();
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
            CacheComponents();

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

            if (UseKinematicBody)
            {
                // Disable interpolation while snapping to a recycled pooled position so it never streaks across screen.
                _rb.interpolation = RigidbodyInterpolation2D.None;
                _rb.position = transform.position;
                _rb.rotation = 0f;
                if (_movementEnabled)
                {
                    _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
                }
            }

            RestoreSolidVisual();
        }

        /// <summary>Snaps a static kinematic body to its freshly configured pooled transform with zero interpolation ghosting.</summary>
        public void SyncStaticBodyPosition()
        {
            CacheComponents();
            if (UseKinematicBody)
            {
                _rb.interpolation = RigidbodyInterpolation2D.None;
                _rb.position = transform.position;
                _rb.rotation = 0f;
            }
        }

        /// <summary>Freezes movement, rotation, and blinking in place on Game Over without altering visuals.</summary>
        public void FreezeInPlace()
        {
            _movementEnabled = false;
            _blinkEnabled = false;
            _rotationEnabled = false;
            if (UseKinematicBody)
            {
                _rb.interpolation = RigidbodyInterpolation2D.None;
            }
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
            if (UseKinematicBody)
            {
                _rb.interpolation = RigidbodyInterpolation2D.None;
            }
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

        private float EvaluateOffsetX(float t)
        {
            float wave = _dynamicTiming
                ? (Mathf.Sin(t * _driftSpeed + _phaseOffset)
                   + 0.25f * Mathf.Sin(t * _driftSpeed * 1.65f + _phaseOffset * 1.3f)) / 1.25f
                : Mathf.Sin(t * _driftSpeed + _phaseOffset);

            return Mathf.Clamp(_originLocalPosition.x + wave * _driftAmplitude, _minLocalX, _maxLocalX);
        }

        private void FixedUpdate()
        {
            if (!_movementEnabled || !UseKinematicBody) return;

            _elapsed += Time.fixedDeltaTime;
            float nextLocalX = EvaluateOffsetX(_elapsed);
            Vector3 localPos = new Vector3(nextLocalX, _originLocalPosition.y, _originLocalPosition.z);
            Vector3 worldPos = transform.parent != null ? transform.parent.TransformPoint(localPos) : localPos;
            _rb.MovePosition(new Vector2(worldPos.x, worldPos.y));
        }

        private void Update()
        {
            if (!_movementEnabled && !_blinkEnabled && !_rotationEnabled) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_movementEnabled && !UseKinematicBody)
            {
                _elapsed += dt;
                float nextX = EvaluateOffsetX(_elapsed);
                transform.localPosition = new Vector3(nextX, _originLocalPosition.y, _originLocalPosition.z);
            }
            else if (!_movementEnabled && (_blinkEnabled || _rotationEnabled))
            {
                _elapsed += dt;
            }

            if (_rotationEnabled)
            {
                _currentAngle = (_currentAngle + _rotationSpeedDeg * dt) % 360f;
                transform.localRotation = Quaternion.Euler(0f, 0f, _currentAngle);
            }

            if (_blinkEnabled)
            {
                UpdateDisappearing(_elapsed);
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
