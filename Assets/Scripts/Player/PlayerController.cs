using System;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace AmazingBricks
{
    [RequireComponent(typeof(PlayerPhysics))]
    public class PlayerController : MonoBehaviour
    {
        [SerializeField] private GameConfig config;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [Tooltip("Tint the sprite with GameConfig.playerColor. Disable for the pre-coloured faceted diamond.")]
        [SerializeField] private bool tintSprite = true;

        private PlayerPhysics _physics;
        private CameraFollow _cameraFollow;
        private bool _inputEnabled;
        private bool _isAlive;
        private float _jumpPulseTimer;
        private Vector3 _baseScale;

        public PlayerPhysics Physics => _physics != null ? _physics : GetComponent<PlayerPhysics>();
        public bool IsAlive => _isAlive;
        public DeathCause LastDeathCause { get; private set; }

        public event Action<int> OnPlayerJumped;
        public event Action OnPlayerDied;
        public event Action<ObstacleGate> OnPlayerPassedGate;

        private void Awake()
        {
            _physics = GetComponent<PlayerPhysics>();
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }
        }

        public void Initialize(GameConfig gameConfig, CameraFollow cameraFollow)
        {
            if (gameConfig != null)
            {
                config = gameConfig;
            }

            _cameraFollow = cameraFollow;
            _physics = GetComponent<PlayerPhysics>();
            _physics.Initialize(config);

            _physics.OnObstacleHit -= HandleObstacleHit;
            _physics.OnObstacleHit += HandleObstacleHit;
            _physics.OnGatePassed -= HandleGatePassed;
            _physics.OnGatePassed += HandleGatePassed;

            float size = config != null ? config.playerSquareSize : 0.42f;
            _baseScale = new Vector3(size, size, 1f);

            if (spriteRenderer != null)
            {
                spriteRenderer.color = PlayerTint;
            }
        }

        private void OnDestroy()
        {
            if (_physics != null)
            {
                _physics.OnObstacleHit -= HandleObstacleHit;
                _physics.OnGatePassed -= HandleGatePassed;
            }
        }

        public void PrepareForRun(bool visible)
        {
            _isAlive = true;
            _jumpPulseTimer = 0f;
            JumpCount = 0;
            RejectedInputCount = 0;
            LastDeathCause = DeathCause.None;
            _lastInputTime = -10f;
            _physics.ResetToStart();
            transform.localScale = _baseScale;
            if (spriteRenderer != null)
            {
                spriteRenderer.enabled = visible;
                spriteRenderer.color = PlayerTint;
            }
        }

        private Color PlayerTint => tintSprite ? (config != null ? config.playerColor : Color.black) : Color.white;

        public void ConfigureVisual(SpriteRenderer visual, bool tint)
        {
            spriteRenderer = visual;
            tintSprite = tint;
        }

        public void SetInputEnabled(bool enabled)
        {
            _inputEnabled = enabled;
        }

        public void SetVisible(bool visible)
        {
            if (spriteRenderer != null)
            {
                spriteRenderer.enabled = visible;
            }
        }

        public void TriggerJump(int direction)
        {
            if (!_isAlive)
            {
                return;
            }

            int dir = direction < 0 ? -1 : 1;
            _physics.ApplyJump(dir);
            _jumpPulseTimer = 0.12f;
            _lastInputTime = Time.unscaledTime;
            JumpCount++;
            OnPlayerJumped?.Invoke(dir);
        }

        /// <summary>Total jumps since the last <see cref="PrepareForRun"/> (diagnostics and tests).</summary>
        public int JumpCount { get; private set; }

        /// <summary>Taps rejected by the debounce filter since the last <see cref="PrepareForRun"/>.</summary>
        public int RejectedInputCount { get; private set; }

        private float _lastInputTime = -10f;

        private void Update()
        {
            UpdateJumpPulseAnimation();

            if (!_isAlive)
            {
                return;
            }

            if (_inputEnabled && TryReadDirectionalInput(out int direction))
            {
                float minInterval = config != null ? config.minInputInterval : 0.045f;
                if (Time.unscaledTime - _lastInputTime >= minInterval)
                {
                    TriggerJump(direction);
                }
                else
                {
                    RejectedInputCount++;
                }
            }

            if (_physics.IsSimulated && _cameraFollow != null)
            {
                float margin = config != null ? config.fallOutBottomMargin : 0.65f;
                if (transform.position.y < _cameraFollow.CameraBottomY - margin)
                {
                    LastDeathCause = DeathCause.FellOut;
                    HandleObstacleHit();
                }
            }
        }

        private void UpdateJumpPulseAnimation()
        {
            if (_jumpPulseTimer <= 0f)
            {
                if (transform.localScale != _baseScale && _baseScale.sqrMagnitude > 0.001f)
                {
                    transform.localScale = _baseScale;
                }
                return;
            }

            _jumpPulseTimer = Mathf.Max(0f, _jumpPulseTimer - Time.deltaTime);
            float t = _jumpPulseTimer / 0.12f;
            float scaleBoost = 1f + 0.12f * Mathf.Sin(t * Mathf.PI);
            transform.localScale = _baseScale * scaleBoost;
        }

        private bool TryReadDirectionalInput(out int direction)
        {
            direction = 0;

#if ENABLE_INPUT_SYSTEM
            // Mobile touch input via New Input System
            if (Touchscreen.current != null)
            {
                var touches = Touchscreen.current.touches;
                for (int i = 0; i < touches.Count; i++)
                {
                    var touch = touches[i];
                    if (touch.press.wasPressedThisFrame)
                    {
                        int touchId = touch.touchId.ReadValue();
                        if (IsPointerOverInteractiveUI(touchId))
                        {
                            continue;
                        }

                        Vector2 pos = touch.position.ReadValue();
                        direction = pos.x < Screen.width * 0.5f ? -1 : 1;
                        return true;
                    }
                }
            }

            // Mouse click fallback for Editor / Desktop testing
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                if (!IsPointerOverInteractiveUI(-1))
                {
                    Vector2 pos = Mouse.current.position.ReadValue();
                    direction = pos.x < Screen.width * 0.5f ? -1 : 1;
                    return true;
                }
            }

            // Keyboard left/right arrows or A/D for desktop testing
            if (Keyboard.current != null)
            {
                if (Keyboard.current.leftArrowKey.wasPressedThisFrame || Keyboard.current.aKey.wasPressedThisFrame)
                {
                    direction = -1;
                    return true;
                }

                if (Keyboard.current.rightArrowKey.wasPressedThisFrame || Keyboard.current.dKey.wasPressedThisFrame)
                {
                    direction = 1;
                    return true;
                }
            }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.touchCount > 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch touch = Input.GetTouch(i);
                    if (touch.phase == UnityEngine.TouchPhase.Began)
                    {
                        if (IsPointerOverInteractiveUI(touch.fingerId))
                        {
                            continue;
                        }

                        direction = touch.position.x < Screen.width * 0.5f ? -1 : 1;
                        return true;
                    }
                }
            }
            else if (Input.GetMouseButtonDown(0))
            {
                if (!IsPointerOverInteractiveUI(-1))
                {
                    direction = Input.mousePosition.x < Screen.width * 0.5f ? -1 : 1;
                    return true;
                }
            }

            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A))
            {
                direction = -1;
                return true;
            }

            if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D))
            {
                direction = 1;
                return true;
            }
#endif

            return false;
        }

        private static bool IsPointerOverInteractiveUI(int pointerId)
        {
            if (EventSystem.current == null)
            {
                return false;
            }

            return pointerId >= 0
                ? EventSystem.current.IsPointerOverGameObject(pointerId)
                : EventSystem.current.IsPointerOverGameObject();
        }

        private void HandleObstacleHit()
        {
            if (!_isAlive)
            {
                return;
            }

            if (LastDeathCause == DeathCause.None && _physics != null)
            {
                LastDeathCause = _physics.LastDeathCause;
            }

            _isAlive = false;
            _inputEnabled = false;
            _physics.SetSimulated(false);
            OnPlayerDied?.Invoke();
        }

        private void HandleGatePassed(ObstacleGate gate)
        {
            if (!_isAlive || gate == null)
            {
                return;
            }

            OnPlayerPassedGate?.Invoke(gate);
        }
    }
}
