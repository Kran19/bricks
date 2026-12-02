using UnityEngine;

namespace AmazingBricks
{
    [ExecuteAlways]
    [RequireComponent(typeof(RectTransform))]
    public class MobileSafeArea : MonoBehaviour
    {
        [SerializeField] private bool applyTop = true;
        [SerializeField] private bool applyBottom = true;
        [SerializeField] private bool applyLeft = true;
        [SerializeField] private bool applyRight = true;

        private RectTransform _rectTransform;
        private Rect _lastSafeArea = Rect.zero;
        private Vector2Int _lastScreenSize = Vector2Int.zero;
        private ScreenOrientation _lastOrientation = ScreenOrientation.AutoRotation;

        private void Awake()
        {
            _rectTransform = GetComponent<RectTransform>();
            Refresh();
        }

        private void OnEnable()
        {
            _rectTransform = GetComponent<RectTransform>();
            Refresh();
        }

        private void Update()
        {
            if (Screen.safeArea != _lastSafeArea ||
                Screen.width != _lastScreenSize.x ||
                Screen.height != _lastScreenSize.y ||
                Screen.orientation != _lastOrientation)
            {
                Refresh();
            }
        }

        public void Refresh()
        {
            if (_rectTransform == null)
            {
                _rectTransform = GetComponent<RectTransform>();
            }

            if (_rectTransform == null || Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            ApplySafeArea(Screen.safeArea, Screen.width, Screen.height);
            _lastSafeArea = Screen.safeArea;
            _lastScreenSize = new Vector2Int(Screen.width, Screen.height);
            _lastOrientation = Screen.orientation;
        }

        public void ApplySafeArea(Rect safeArea, int screenWidth, int screenHeight)
        {
            if (_rectTransform == null)
            {
                _rectTransform = GetComponent<RectTransform>();
            }

            if (_rectTransform == null || screenWidth <= 0 || screenHeight <= 0)
            {
                return;
            }

            Vector2 anchorMin = safeArea.position;
            Vector2 anchorMax = safeArea.position + safeArea.size;

            anchorMin.x = applyLeft ? Mathf.Clamp01(anchorMin.x / screenWidth) : 0f;
            anchorMin.y = applyBottom ? Mathf.Clamp01(anchorMin.y / screenHeight) : 0f;
            anchorMax.x = applyRight ? Mathf.Clamp01(anchorMax.x / screenWidth) : 1f;
            anchorMax.y = applyTop ? Mathf.Clamp01(anchorMax.y / screenHeight) : 1f;

            _rectTransform.anchorMin = anchorMin;
            _rectTransform.anchorMax = anchorMax;
            _rectTransform.offsetMin = Vector2.zero;
            _rectTransform.offsetMax = Vector2.zero;
        }
    }
}
