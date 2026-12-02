using UnityEngine;

namespace AmazingBricks
{
    /// <summary>
    /// Lightweight player feedback: a soft jump trail while airborne and a pooled shatter burst
    /// (diamond shards in brand colours) on collision. No per-frame allocations.
    /// </summary>
    public class PlayerFx : MonoBehaviour
    {
        private struct Shard
        {
            public Transform transform;
            public SpriteRenderer renderer;
            public Vector2 velocity;
            public float spin;
            public float age;
            public float life;
            public float baseScale;
            public bool alive;
        }

        [SerializeField] private PlayerController player;
        [SerializeField] private PlayerPhysics physics;
        [SerializeField] private TrailRenderer trail;
        [SerializeField] private Sprite shardSprite;
        [SerializeField] private Color[] shardColors;
        [SerializeField] private int shardCount = 16;
        [SerializeField] private float shardGravity = -14f;

        private Shard[] _shards;
        private Vector3 _lastPosition;
        private bool _hasLastPosition;

        public void Configure(PlayerController playerController, PlayerPhysics playerPhysics, TrailRenderer trailRenderer, Sprite shard, Color[] colors)
        {
            player = playerController;
            physics = playerPhysics;
            trail = trailRenderer;
            shardSprite = shard;
            shardColors = colors;
        }

        private void Start()
        {
            if (shardSprite != null) EnsurePool();
        }

        private void OnEnable()
        {
            if (player != null)
            {
                player.OnPlayerDied -= HandleDied;
                player.OnPlayerDied += HandleDied;
            }
        }

        private void OnDisable()
        {
            if (player != null) player.OnPlayerDied -= HandleDied;
        }

        private void EnsurePool()
        {
            if (_shards != null) return;
            _shards = new Shard[shardCount];
            for (int i = 0; i < shardCount; i++)
            {
                GameObject go = new GameObject("Shard");
                go.transform.SetParent(null, false);
                go.hideFlags = HideFlags.DontSave;
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = shardSprite;
                sr.sortingOrder = 20;
                go.SetActive(false);
                _shards[i] = new Shard { transform = go.transform, renderer = sr };
            }
        }

        private void OnDestroy()
        {
            if (_shards == null) return;
            foreach (Shard s in _shards)
            {
                if (s.transform != null) Destroy(s.transform.gameObject);
            }
        }

        private void HandleDied()
        {
            if (shardSprite == null) return;
            EnsurePool();
            Vector3 origin = transform.position;
            for (int i = 0; i < _shards.Length; i++)
            {
                Shard s = _shards[i];
                float angle = (i / (float)_shards.Length) * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
                float speed = Random.Range(2.2f, 4.6f);
                s.velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed + Vector2.up * 1.5f;
                s.spin = Random.Range(-720f, 720f);
                s.age = 0f;
                s.life = Random.Range(0.5f, 0.8f);
                s.baseScale = Random.Range(0.35f, 0.7f);
                s.alive = true;
                s.renderer.color = shardColors != null && shardColors.Length > 0 ? shardColors[i % shardColors.Length] : Color.black;
                s.transform.position = origin;
                s.transform.localScale = Vector3.one * s.baseScale;
                s.transform.gameObject.SetActive(true);
                _shards[i] = s;
            }

            if (trail != null) trail.emitting = false;
        }

        private void LateUpdate()
        {
            // Trail only while airborne; clear it whenever the player teleports (run reset).
            Vector3 pos = transform.position;
            if (trail != null)
            {
                if (_hasLastPosition && (pos - _lastPosition).sqrMagnitude > 4f)
                {
                    trail.Clear();
                }

                trail.emitting = physics != null && physics.IsSimulated && player != null && player.IsAlive;
            }

            _lastPosition = pos;
            _hasLastPosition = true;

            if (_shards == null) return;
            float dt = Time.deltaTime;
            for (int i = 0; i < _shards.Length; i++)
            {
                Shard s = _shards[i];
                if (!s.alive) continue;
                s.age += dt;
                s.velocity.y += shardGravity * dt;
                s.transform.position += (Vector3)(s.velocity * dt);
                s.transform.rotation *= Quaternion.Euler(0f, 0f, s.spin * dt);
                float k = Mathf.Clamp01(1f - s.age / s.life);
                s.transform.localScale = Vector3.one * (s.baseScale * (0.4f + 0.6f * k));
                Color c = s.renderer.color;
                c.a = k;
                s.renderer.color = c;
                if (s.age >= s.life)
                {
                    s.alive = false;
                    s.transform.gameObject.SetActive(false);
                }

                _shards[i] = s;
            }
        }
    }
}
