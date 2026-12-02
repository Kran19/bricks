using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AmazingBricks
{
    /// <summary>
    /// Tactile motion for buttons: the face sinks into its bevel ledge on press, springs back with a
    /// small overshoot on release, lifts slightly on hover and can breathe with an idle pulse.
    /// Disabled buttons never animate. Runs on unscaled time so it works while the game is paused.
    /// </summary>
    public class UIButtonJuice : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private RectTransform faceRect;
        [SerializeField] private float pressOffsetY = -7f;
        [SerializeField] private float pressedScale = 0.96f;
        [SerializeField] private float hoverScale = 1.02f;
        [SerializeField] private float springSpeed = 20f;
        [SerializeField] private bool enableIdlePulse;
        [SerializeField] private float idlePulseAmount = 0.018f;
        [SerializeField] private float idlePulseSpeed = 2.6f;

        private RectTransform _rootRect;
        private Selectable _selectable;
        private Vector2 _baseFacePos;
        private bool _baseCached;
        private bool _isPressed;
        private bool _isHovered;
        private float _releaseBounceTimer;
        private Vector3 _currentScale = Vector3.one;

        public void Configure(RectTransform buttonFace, float offsetY = -7f, bool idlePulse = false)
        {
            faceRect = buttonFace;
            pressOffsetY = offsetY;
            enableIdlePulse = idlePulse;
            _baseCached = false;
            CacheBase();
        }

        private void Awake()
        {
            CacheBase();
        }

        private void OnEnable()
        {
            CacheBase();
            _isPressed = false;
            _isHovered = false;
            _releaseBounceTimer = 0f;
            _currentScale = Vector3.one;
            if (_rootRect != null) _rootRect.localScale = Vector3.one;
            if (faceRect != null && _baseCached) faceRect.anchoredPosition = _baseFacePos;
        }

        private void CacheBase()
        {
            if (_rootRect == null) _rootRect = GetComponent<RectTransform>();
            if (_selectable == null) _selectable = GetComponent<Selectable>();
            if (!_baseCached && faceRect != null)
            {
                _baseFacePos = faceRect.anchoredPosition;
                _baseCached = true;
            }
        }

        private bool IsInteractable => _selectable == null || _selectable.IsInteractable();

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!IsInteractable) return;
            _isPressed = true;
            _releaseBounceTimer = 0f;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (_isPressed)
            {
                _isPressed = false;
                _releaseBounceTimer = 0.18f;
            }
        }

        public void OnPointerEnter(PointerEventData eventData) => _isHovered = true;

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            _isPressed = false;
        }

        private void Update()
        {
            if (!Application.isPlaying || _rootRect == null)
            {
                return;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            bool interactable = IsInteractable;
            float target = 1f;

            if (!interactable)
            {
                _isPressed = false;
            }
            else if (_isPressed)
            {
                target = pressedScale;
            }
            else if (_releaseBounceTimer > 0f)
            {
                _releaseBounceTimer = Mathf.Max(0f, _releaseBounceTimer - dt);
                target = 1f + 0.045f * Mathf.Sin(_releaseBounceTimer / 0.18f * Mathf.PI);
            }
            else if (_isHovered)
            {
                target = hoverScale;
            }
            else if (enableIdlePulse)
            {
                target = 1f + idlePulseAmount * Mathf.Sin(Time.unscaledTime * idlePulseSpeed);
            }

            _currentScale = Vector3.Lerp(_currentScale, Vector3.one * target, 1f - Mathf.Exp(-springSpeed * dt));
            _rootRect.localScale = _currentScale;

            if (faceRect != null && _baseCached)
            {
                Vector2 targetPos = _isPressed ? _baseFacePos + new Vector2(0f, pressOffsetY) : _baseFacePos;
                faceRect.anchoredPosition = Vector2.Lerp(faceRect.anchoredPosition, targetPos, 1f - Mathf.Exp(-springSpeed * 1.4f * dt));
            }
        }
    }
}
