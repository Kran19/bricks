using System;
using UnityEngine;

namespace AmazingBricks
{
    public class FloatingDecorAnimator : MonoBehaviour
    {
        [Serializable]
        public struct FloatingItem
        {
            public RectTransform target;
            public float amplitudeY;
            public float amplitudeX;
            public float speed;
            public float phaseOffset;
            public float rotationAmplitude;
            [Tooltip("Scale breathing (e.g. a ground shadow shrinking while the diamond rises). 0 = off.")]
            public float scaleAmplitude;
        }

        [SerializeField] private FloatingItem[] items;

        private Vector2[] _basePositions;
        private float[] _baseRotations;
        private bool _cached;

        public void Configure(FloatingItem[] decorItems)
        {
            items = decorItems;
            _cached = false;
            CacheBases();
        }

        private void Awake()
        {
            CacheBases();
        }

        private void OnEnable()
        {
            CacheBases();
        }

        private void CacheBases()
        {
            if (_cached || items == null)
            {
                return;
            }

            _basePositions = new Vector2[items.Length];
            _baseRotations = new float[items.Length];

            for (int i = 0; i < items.Length; i++)
            {
                if (items[i].target != null)
                {
                    _basePositions[i] = items[i].target.anchoredPosition;
                    _baseRotations[i] = items[i].target.localEulerAngles.z;
                }
            }

            _cached = true;
        }

        private void Update()
        {
            if (!Application.isPlaying || !_cached || items == null)
            {
                return;
            }

            float time = Time.unscaledTime;
            for (int i = 0; i < items.Length; i++)
            {
                FloatingItem item = items[i];
                if (item.target == null)
                {
                    continue;
                }

                float phase = time * item.speed + item.phaseOffset;
                float dy = Mathf.Sin(phase) * item.amplitudeY;
                float dx = Mathf.Cos(phase * 0.72f) * item.amplitudeX;
                item.target.anchoredPosition = _basePositions[i] + new Vector2(dx, dy);

                if (Mathf.Abs(item.rotationAmplitude) > 0.01f)
                {
                    float dz = Mathf.Sin(phase * 0.85f) * item.rotationAmplitude;
                    item.target.localRotation = Quaternion.Euler(0f, 0f, _baseRotations[i] + dz);
                }

                if (Mathf.Abs(item.scaleAmplitude) > 0.0001f)
                {
                    float s = 1f + Mathf.Sin(phase) * item.scaleAmplitude;
                    item.target.localScale = new Vector3(s, s, 1f);
                }
            }
        }
    }
}
