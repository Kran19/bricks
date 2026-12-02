using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AmazingBricks
{
    /// <summary>
    /// Lightweight pooled UI confetti for NEW BEST celebrations: diamonds, bricks and dots in the
    /// brand palette, launched in a fan with gravity, spin and fade. No allocations after warm-up.
    /// </summary>
    public class CelebrationBurst : MonoBehaviour
    {
        private struct Piece
        {
            public RectTransform rect;
            public Image image;
            public Vector2 velocity;
            public float spin;
            public float age;
            public float life;
            public bool alive;
        }

        [SerializeField] private Sprite[] shapes;
        [SerializeField] private Color[] palette;
        [SerializeField] private int poolSize = 36;
        [SerializeField] private float gravity = -2600f;

        private readonly List<Piece> _pieces = new List<Piece>();
        private RectTransform _root;

        public void Configure(Sprite[] shapeSprites, Color[] colors)
        {
            shapes = shapeSprites;
            palette = colors;
        }

        private void EnsurePool()
        {
            if (_pieces.Count > 0) return;
            _root = GetComponent<RectTransform>();
            for (int i = 0; i < poolSize; i++)
            {
                GameObject go = new GameObject("Confetti", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(transform, false);
                Image img = go.GetComponent<Image>();
                img.raycastTarget = false;
                go.SetActive(false);
                _pieces.Add(new Piece { rect = go.GetComponent<RectTransform>(), image = img });
            }
        }

        public void Burst(Vector2 origin, int count = 28)
        {
            if (!Application.isPlaying || shapes == null || shapes.Length == 0)
            {
                return;
            }

            EnsurePool();
            int launched = 0;
            for (int i = 0; i < _pieces.Count && launched < count; i++)
            {
                Piece p = _pieces[i];
                if (p.alive) continue;

                float angle = Random.Range(28f, 152f) * Mathf.Deg2Rad;
                float speed = Random.Range(900f, 1700f);
                p.velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
                p.spin = Random.Range(-540f, 540f);
                p.age = 0f;
                p.life = Random.Range(0.9f, 1.4f);
                p.alive = true;

                p.image.sprite = shapes[Random.Range(0, shapes.Length)];
                Color c = palette != null && palette.Length > 0 ? palette[Random.Range(0, palette.Length)] : Color.white;
                p.image.color = c;
                float size = Random.Range(16f, 30f);
                p.rect.sizeDelta = new Vector2(size, size * Random.Range(0.8f, 1.25f));
                p.rect.anchoredPosition = origin;
                p.rect.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                p.rect.gameObject.SetActive(true);
                _pieces[i] = p;
                launched++;
            }
        }

        public void Clear()
        {
            for (int i = 0; i < _pieces.Count; i++)
            {
                Piece p = _pieces[i];
                p.alive = false;
                if (p.rect != null) p.rect.gameObject.SetActive(false);
                _pieces[i] = p;
            }
        }

        private void OnDisable()
        {
            Clear();
        }

        private void Update()
        {
            if (_pieces.Count == 0) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            for (int i = 0; i < _pieces.Count; i++)
            {
                Piece p = _pieces[i];
                if (!p.alive) continue;

                p.age += dt;
                p.velocity.y += gravity * dt;
                p.velocity.x *= 1f - 1.2f * dt;
                p.rect.anchoredPosition += p.velocity * dt;
                p.rect.localRotation *= Quaternion.Euler(0f, 0f, p.spin * dt);

                float fade = Mathf.Clamp01((p.life - p.age) / 0.3f);
                Color c = p.image.color;
                c.a = fade;
                p.image.color = c;

                if (p.age >= p.life)
                {
                    p.alive = false;
                    p.rect.gameObject.SetActive(false);
                }

                _pieces[i] = p;
            }
        }
    }
}
