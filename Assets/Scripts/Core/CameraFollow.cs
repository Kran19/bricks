using UnityEngine;

namespace AmazingBricks
{
    [RequireComponent(typeof(Camera))]
    public class CameraFollow : MonoBehaviour
    {
        [SerializeField] private GameConfig config;
        [SerializeField] private Transform target;

        private Camera _camera;
        private float _highestCameraY;
        private float _velocityY;
        private int _lastScreenWidth;
        private int _lastScreenHeight;
        private bool _followEnabled;

        public Camera ManagedCamera => _camera != null ? _camera : GetComponent<Camera>();
        public float CameraTopY => transform.position.y + ManagedCamera.orthographicSize;
        public float CameraBottomY => transform.position.y - ManagedCamera.orthographicSize;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            ApplyVisualDefaults();
            UpdateResponsiveOrthographicSize();
        }

        public void Initialize(GameConfig gameConfig, Transform followTarget)
        {
            if (gameConfig != null)
            {
                config = gameConfig;
            }

            if (followTarget != null)
            {
                target = followTarget;
            }

            _camera = GetComponent<Camera>();
            ApplyVisualDefaults();
            UpdateResponsiveOrthographicSize();
            ResetPosition();
        }

        public void SetFollowEnabled(bool enabled)
        {
            _followEnabled = enabled;
        }

        public void ResetPosition()
        {
            _velocityY = 0f;
            _highestCameraY = 0f;
            transform.position = new Vector3(0f, 0f, -10f);
        }

        private void LateUpdate()
        {
            if (Screen.width != _lastScreenWidth || Screen.height != _lastScreenHeight)
            {
                UpdateResponsiveOrthographicSize();
            }

            if (!_followEnabled || target == null)
            {
                return;
            }

            float offsetY = config != null ? config.cameraFollowOffsetY : 1.4f;
            float smoothTime = config != null ? config.cameraSmoothTime : 0.14f;
            float desiredY = target.position.y + offsetY;

            if (desiredY > _highestCameraY)
            {
                _highestCameraY = desiredY;
            }

            Vector3 pos = transform.position;
            pos.y = Mathf.SmoothDamp(pos.y, _highestCameraY, ref _velocityY, smoothTime);
            transform.position = pos;
        }

        public void UpdateResponsiveOrthographicSize()
        {
            if (_camera == null)
            {
                _camera = GetComponent<Camera>();
            }

            _lastScreenWidth = Screen.width;
            _lastScreenHeight = Screen.height;

            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 9f / 16f;
            _camera.orthographic = true;
            _camera.orthographicSize = ComputeOrthographicSize(aspect, config);
        }

        public static float ComputeOrthographicSize(float aspectRatio, GameConfig gameConfig)
        {
            float safeAspect = Mathf.Max(0.25f, aspectRatio);
            float baseOrtho = gameConfig != null ? gameConfig.baseOrthographicSize : 5.0f;
            float targetPlayfieldWidth = gameConfig != null ? gameConfig.playfieldWidth : 5.625f;

            // Ensure the full playfield width always fits cleanly on narrow tall phones (e.g. 9:19.5 / 9:21)
            // while keeping vertical visibility comfortable on wider tablets (e.g. 3:4 iPad).
            float requiredOrthoForWidth = (targetPlayfieldWidth * 0.5f) / safeAspect;
            return Mathf.Max(baseOrtho, requiredOrthoForWidth);
        }

        private void ApplyVisualDefaults()
        {
            if (_camera == null)
            {
                return;
            }

            _camera.orthographic = true;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = config != null ? config.backgroundColor : Color.white;
        }
    }
}
