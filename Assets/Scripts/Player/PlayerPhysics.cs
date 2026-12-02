using System;
using UnityEngine;

namespace AmazingBricks
{
    public enum DeathCause
    {
        None = 0,
        HitGateBar = 1,
        HitSmallBrick = 2,
        FellOut = 3
    }

    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(BoxCollider2D))]
    public class PlayerPhysics : MonoBehaviour
    {
        [SerializeField] private GameConfig config;

        private Rigidbody2D _rb;
        private BoxCollider2D _collider;
        private bool _isSimulated;
        private float _halfDiamondSpan;
        private float _speedMultiplier = 1f;

        public Rigidbody2D Body => _rb != null ? _rb : GetComponent<Rigidbody2D>();
        public Vector2 Velocity => Body != null ? Body.linearVelocity : Vector2.zero;
        public bool IsSimulated => _isSimulated;
        public float SpeedMultiplier => _speedMultiplier;
        public JumpKinematics Kinematics => JumpKinematics.FromConfig(config, _speedMultiplier);
        public DeathCause LastDeathCause { get; private set; }
        public Vector2 LastImpactPoint { get; private set; }

        private float BaseGravityScale => config != null ? config.gravityScale : 2.95f;

        /// <summary>
        /// Physics time-scale from the difficulty curve. Jump velocity scales by s and gravity by s², so arcs keep
        /// exactly the same shape (fairness) while the game plays faster.
        /// </summary>
        public void SetSpeedMultiplier(float speed)
        {
            _speedMultiplier = Mathf.Clamp(speed, 0.5f, 2f);
            if (_rb != null && _isSimulated)
            {
                _rb.gravityScale = BaseGravityScale * _speedMultiplier * _speedMultiplier;
            }
        }

        public event Action OnObstacleHit;
        public event Action<ObstacleGate> OnGatePassed;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _collider = GetComponent<BoxCollider2D>();
            ConfigureComponents();
        }

        public void Initialize(GameConfig gameConfig)
        {
            if (gameConfig != null)
            {
                config = gameConfig;
            }

            _rb = GetComponent<Rigidbody2D>();
            _collider = GetComponent<BoxCollider2D>();
            ConfigureComponents();
        }

        private void ConfigureComponents()
        {
            float size = config != null ? config.playerSquareSize : 0.42f;
            transform.localScale = new Vector3(size, size, 1f);
            transform.rotation = Quaternion.Euler(0f, 0f, 45f);
            _halfDiamondSpan = size * 0.70710678f;

            if (_rb != null)
            {
                _rb.bodyType = RigidbodyType2D.Kinematic;
                _rb.gravityScale = config != null ? config.gravityScale : 2.95f;
                _rb.freezeRotation = true;
                _rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
                _rb.linearDamping = 0f;
                _rb.angularDamping = 0f;
            }

            if (_collider != null)
            {
                _collider.isTrigger = false;
                // Forgiving inner hitbox: ~11% inset inside the visual diamond tips so near-misses feel fair.
                float scale = config != null ? Mathf.Clamp(config.playerColliderScale, 0.65f, 0.95f) : 0.78f;
                _collider.size = new Vector2(scale, scale);
            }
        }

        public void ResetToStart()
        {
            LastDeathCause = DeathCause.None;
            LastImpactPoint = Vector2.zero;
            SetSimulated(false);
            Vector2 startPos = config != null ? config.playerStartPosition : new Vector2(0f, -0.35f);
            transform.position = new Vector3(startPos.x, startPos.y, 0f);
            transform.rotation = Quaternion.Euler(0f, 0f, 45f);
            if (_rb != null)
            {
                _rb.position = startPos;
                _rb.linearVelocity = Vector2.zero;
                _rb.angularVelocity = 0f;
            }
            Physics2D.SyncTransforms();
        }

        public void SetSimulated(bool active)
        {
            _isSimulated = active;
            if (_rb == null)
            {
                _rb = GetComponent<Rigidbody2D>();
            }

            if (active)
            {
                _rb.bodyType = RigidbodyType2D.Dynamic;
                _rb.gravityScale = BaseGravityScale * _speedMultiplier * _speedMultiplier;
            }
            else
            {
                _rb.linearVelocity = Vector2.zero;
                _rb.angularVelocity = 0f;
                _rb.bodyType = RigidbodyType2D.Kinematic;
            }
        }

        public void ApplyJump(int horizontalDirection)
        {
            int dir = horizontalDirection < 0 ? -1 : 1;
            if (!_isSimulated)
            {
                SetSimulated(true);
            }

            float vx = dir * (config != null ? config.jumpHorizontalVelocity : 3.35f) * _speedMultiplier;
            float vy = (config != null ? config.jumpVerticalVelocity : 8.4f) * _speedMultiplier;
            _rb.linearVelocity = new Vector2(vx, vy);
        }

        private void FixedUpdate()
        {
            if (!_isSimulated || _rb == null)
            {
                return;
            }

            Vector2 vel = _rb.linearVelocity;
            float maxFall = (config != null ? config.maxFallSpeed : 13.5f) * _speedMultiplier;
            if (vel.y < -maxFall)
            {
                vel.y = -maxFall;
                _rb.linearVelocity = vel;
            }

            // Keep player cleanly within horizontal portrait playfield boundaries with soft rebound.
            float playfieldHalf = config != null ? config.PlayfieldHalfWidth : 2.8125f;
            float limitX = Mathf.Max(0.25f, playfieldHalf - _halfDiamondSpan);
            Vector2 pos = _rb.position;

            if (pos.x < -limitX)
            {
                pos.x = -limitX;
                _rb.position = pos;
                if (vel.x < 0f)
                {
                    _rb.linearVelocity = new Vector2(-vel.x * 0.35f, vel.y);
                }
            }
            else if (pos.x > limitX)
            {
                pos.x = limitX;
                _rb.position = pos;
                if (vel.x > 0f)
                {
                    _rb.linearVelocity = new Vector2(-vel.x * 0.35f, vel.y);
                }
            }
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (!_isSimulated)
            {
                return;
            }

            if (collision.collider != null && collision.collider.TryGetComponent(out ObstacleHazard hazard))
            {
                LastDeathCause = hazard.isSmallBrick ? DeathCause.HitSmallBrick : DeathCause.HitGateBar;
                LastImpactPoint = collision.contactCount > 0
                    ? collision.GetContact(0).point
                    : (Vector2)transform.position;

                // Briefly highlight the struck brick in soft coral so the player clearly sees what they hit.
                if (collision.collider.TryGetComponent(out SpriteRenderer sr))
                {
                    sr.color = new Color(0.941f, 0.392f, 0.384f, 1f);
                }

                SetSimulated(false);
                OnObstacleHit?.Invoke();
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!_isSimulated || other == null)
            {
                return;
            }

            if (other.TryGetComponent(out ObstacleGateScoreZone zone) && zone.ParentGate != null)
            {
                OnGatePassed?.Invoke(zone.ParentGate);
            }
        }

        public Vector2 SampleJumpArcPoint(Vector2 origin, int horizontalDirection, float elapsedSeconds)
        {
            int dir = horizontalDirection < 0 ? -1 : 1;
            JumpKinematics k = Kinematics;
            float x = origin.x + dir * k.horizontalSpeed * elapsedSeconds;
            float y = origin.y + k.verticalSpeed * elapsedSeconds - 0.5f * k.gravity * elapsedSeconds * elapsedSeconds;
            return new Vector2(x, y);
        }
    }
}
