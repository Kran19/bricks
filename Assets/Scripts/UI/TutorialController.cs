using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace AmazingBricks
{
    /// <summary>
    /// Two-phase tutorial:
    /// 1. HOW TO PLAY instructions screen (illustrated) with a CONTINUE button.
    /// 2. Ready cue over the gameplay ("TAP LEFT OR RIGHT"); the first directional tap starts the run.
    /// </summary>
    public class TutorialController : MonoBehaviour
    {
        [Header("Roots")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private GameObject instructionsRoot;
        [SerializeField] private UIPanelAnimator instructionsAnimator;
        [SerializeField] private GameObject readyRoot;
        [SerializeField] private CanvasGroup readyGroup;

        [Header("Controls")]
        [SerializeField] private Button continueButton;

        [Header("Ready Cue Animation")]
        [SerializeField] private RectTransform leftArrowRect;
        [SerializeField] private RectTransform rightArrowRect;

        private bool _awaitingTap;
        private float _inputLockTimer;
        private float _readyFade;
        private Vector2 _leftArrowBasePos;
        private Vector2 _rightArrowBasePos;
        private bool _basePositionsCached;

        public event Action<int> OnFirstTapDirection;
        public event Action OnContinue;

        public bool IsVisible => panelRoot != null && panelRoot.activeSelf;
        public bool IsInstructionsVisible => IsVisible && instructionsRoot != null && instructionsRoot.activeSelf;
        public bool IsReadyVisible => IsVisible && readyRoot != null && readyRoot.activeSelf;

        public void ConfigureReferences(
            GameObject root,
            GameObject instructions,
            UIPanelAnimator instructionsPanelAnimator,
            GameObject ready,
            CanvasGroup readyCanvasGroup,
            Button continueBtn,
            RectTransform leftArrow,
            RectTransform rightArrow)
        {
            if (continueButton != null) continueButton.onClick.RemoveListener(Continue);
            panelRoot = root;
            instructionsRoot = instructions;
            instructionsAnimator = instructionsPanelAnimator;
            readyRoot = ready;
            readyGroup = readyCanvasGroup;
            continueButton = continueBtn;
            leftArrowRect = leftArrow;
            rightArrowRect = rightArrow;
            if (continueButton != null) continueButton.onClick.AddListener(Continue);
            CacheBasePositions();
        }

        private void Awake()
        {
            if (continueButton != null)
            {
                continueButton.onClick.RemoveListener(Continue);
                continueButton.onClick.AddListener(Continue);
            }
        }

        private void OnDestroy()
        {
            if (continueButton != null) continueButton.onClick.RemoveListener(Continue);
        }

        private void CacheBasePositions()
        {
            if (leftArrowRect != null) _leftArrowBasePos = leftArrowRect.anchoredPosition;
            if (rightArrowRect != null) _rightArrowBasePos = rightArrowRect.anchoredPosition;
            _basePositionsCached = true;
        }

        /// <summary>Show the tutorial. Instructions first when requested, otherwise straight to the ready cue.</summary>
        public void Show(bool showInstructions = false)
        {
            if (!_basePositionsCached) CacheBasePositions();
            if (panelRoot != null) panelRoot.SetActive(true);

            if (showInstructions && instructionsRoot != null)
            {
                instructionsRoot.SetActive(true);
                if (readyRoot != null) readyRoot.SetActive(false);
                if (instructionsAnimator != null) instructionsAnimator.PlayEntrance();
                _awaitingTap = false;
            }
            else
            {
                EnterReadyPhase();
            }
        }

        /// <summary>CONTINUE: leave the instructions and wait for the first directional tap.</summary>
        public void Continue()
        {
            if (!IsVisible) return;
            OnContinue?.Invoke();
            EnterReadyPhase();
        }

        private void EnterReadyPhase()
        {
            if (instructionsRoot != null) instructionsRoot.SetActive(false);
            if (readyRoot != null) readyRoot.SetActive(true);
            _readyFade = 0f;
            if (readyGroup != null) readyGroup.alpha = Application.isPlaying ? 0f : 1f;
            _awaitingTap = true;
            // Debounce so the Play / Continue press can't also trigger the first jump.
            _inputLockTimer = 0.15f;
        }

        public void Hide()
        {
            _awaitingTap = false;
            if (panelRoot != null) panelRoot.SetActive(false);
        }

        public void SimulateDirectionalTap(int direction)
        {
            if (!IsVisible) return;
            int dir = direction < 0 ? -1 : 1;
            _awaitingTap = false;
            Hide();
            OnFirstTapDirection?.Invoke(dir);
        }

        private void Update()
        {
            if (!_awaitingTap || !IsReadyVisible) return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (readyGroup != null && _readyFade < 1f)
            {
                _readyFade = Mathf.Min(1f, _readyFade + dt / 0.25f);
                readyGroup.alpha = _readyFade;
            }

            AnimateArrows();

            if (_inputLockTimer > 0f)
            {
                _inputLockTimer -= dt;
                return;
            }

            if (TryReadFirstTap(out int dir))
            {
                SimulateDirectionalTap(dir);
            }
        }

        private void AnimateArrows()
        {
            float nudge = (Mathf.Sin(Time.unscaledTime * 5.2f) * 0.5f + 0.5f) * 10f;
            if (leftArrowRect != null) leftArrowRect.anchoredPosition = _leftArrowBasePos + new Vector2(-nudge, 0f);
            if (rightArrowRect != null) rightArrowRect.anchoredPosition = _rightArrowBasePos + new Vector2(nudge, 0f);
        }

        private static bool IsOverUI(int pointerId)
        {
            if (EventSystem.current == null) return false;
            return pointerId >= 0 ? EventSystem.current.IsPointerOverGameObject(pointerId) : EventSystem.current.IsPointerOverGameObject();
        }

        private bool TryReadFirstTap(out int direction)
        {
            direction = 0;

#if ENABLE_INPUT_SYSTEM
            if (Touchscreen.current != null)
            {
                var touches = Touchscreen.current.touches;
                for (int i = 0; i < touches.Count; i++)
                {
                    var touch = touches[i];
                    if (touch.press.wasPressedThisFrame)
                    {
                        if (IsOverUI(touch.touchId.ReadValue())) continue;
                        direction = touch.position.ReadValue().x < Screen.width * 0.5f ? -1 : 1;
                        return true;
                    }
                }
            }

            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && !IsOverUI(-1))
            {
                direction = Mouse.current.position.ReadValue().x < Screen.width * 0.5f ? -1 : 1;
                return true;
            }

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
                    if (touch.phase == UnityEngine.TouchPhase.Began && !IsOverUI(touch.fingerId))
                    {
                        direction = touch.position.x < Screen.width * 0.5f ? -1 : 1;
                        return true;
                    }
                }
            }
            else if (Input.GetMouseButtonDown(0) && !IsOverUI(-1))
            {
                direction = Input.mousePosition.x < Screen.width * 0.5f ? -1 : 1;
                return true;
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
    }
}
