using UnityEngine;
using UnityEngine.UI;

namespace AmazingBricks
{
    [ExecuteAlways]
    [RequireComponent(typeof(CanvasScaler))]
    public class ResponsiveCanvasScaler : MonoBehaviour
    {
        [SerializeField] private float referenceAspect = 1080f / 1920f;

        private CanvasScaler _scaler;
        private int _lastWidth;
        private int _lastHeight;

        private void Awake()
        {
            _scaler = GetComponent<CanvasScaler>();
            UpdateMatch();
        }

        private void OnEnable()
        {
            _scaler = GetComponent<CanvasScaler>();
            UpdateMatch();
        }

        private void Update()
        {
            if (Screen.width != _lastWidth || Screen.height != _lastHeight)
            {
                UpdateMatch();
            }
        }

        public void UpdateMatch()
        {
            if (_scaler == null)
            {
                _scaler = GetComponent<CanvasScaler>();
            }

            if (_scaler == null || Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            _lastWidth = Screen.width;
            _lastHeight = Screen.height;

            float currentAspect = (float)Screen.width / Screen.height;
            // Match height on wider screens (iPad, desktop/Free Aspect) so vertical UI never clips;
            // match width on taller narrow phones (19.5:9 / 20:9) so horizontal UI never clips.
            _scaler.matchWidthOrHeight = currentAspect >= referenceAspect ? 1f : 0f;
        }
    }
}
