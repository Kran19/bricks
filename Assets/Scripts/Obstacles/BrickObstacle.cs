using UnityEngine;

namespace AmazingBricks
{
    /// <summary>Primary brick geometry category in Amazing Bricks.</summary>
    public enum BrickObstacleType
    {
        HorizontalRectangle = 0,
        SmallSquare = 1
    }

    /// <summary>
    /// Individual geometric brick obstacle component. Handles clean flat-minimalist sprite rendering
    /// (9-slice rounded corners with zero 3D shadow clutter), forgiving inset 2D collider sizing, and
    /// decoupled collision identification (syncing <see cref="ObstacleHazard"/> for physics checks).
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    [RequireComponent(typeof(BoxCollider2D))]
    public class BrickObstacle : MonoBehaviour
    {
        [SerializeField] private BrickObstacleType obstacleType = BrickObstacleType.HorizontalRectangle;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private BoxCollider2D boxCollider;
        [SerializeField] private ObstacleHazard hazardTag;
        [SerializeField] private BrickMovement brickMovement;

        public BrickObstacleType ObstacleType => obstacleType;
        public SpriteRenderer Renderer => spriteRenderer != null ? spriteRenderer : (spriteRenderer = GetComponent<SpriteRenderer>());
        public BoxCollider2D Collider => boxCollider != null ? boxCollider : (boxCollider = GetComponent<BoxCollider2D>());
        public BrickMovement Movement => brickMovement != null ? brickMovement : (brickMovement = GetComponent<BrickMovement>());
        public Vector2 Size { get; private set; }
        public int ColorThemeIndex { get; private set; }

        private void Awake()
        {
            CacheComponents();
        }

        public void Initialize(BrickObstacleType type, Sprite fallbackSprite, bool withMovement = true)
        {
            obstacleType = type;
            CacheComponents();

            if (Renderer != null)
            {
                if (fallbackSprite != null) Renderer.sprite = fallbackSprite;
                Renderer.sortingOrder = 1;
            }

            if (hazardTag == null) hazardTag = gameObject.AddComponent<ObstacleHazard>();
            hazardTag.isSmallBrick = type == BrickObstacleType.SmallSquare;

            if (withMovement && brickMovement == null)
            {
                brickMovement = gameObject.AddComponent<BrickMovement>();
            }
        }

        /// <summary>
        /// Configures this brick's position, clean geometric size, pastel sprite/tint, forgiving collider inset,
        /// and optional decoupled <see cref="BrickMovement"/> parameters.
        /// </summary>
        public void Configure(
            Vector2 localPosition,
            Vector2 worldSize,
            Sprite themedSprite,
            Color fallbackTint,
            int themeIndex,
            float colliderInset,
            float driftSpeed = 0f,
            float driftAmplitude = 0f,
            float driftPhase = 0f,
            float minLocalX = -100f,
            float maxLocalX = 100f,
            float blinkPeriod = 0f,
            float blinkDutyCycle = 0.58f,
            float blinkPhase = 0f,
            float rotationSpeedDeg = 0f,
            bool dynamicTiming = false)
        {
            CacheComponents();
            Size = worldSize;
            ColorThemeIndex = themeIndex;

            transform.localPosition = new Vector3(localPosition.x, localPosition.y, 0f);
            transform.localRotation = Quaternion.identity;

            float inset = Mathf.Clamp(colliderInset, 0f, 0.08f);
            float colW = Mathf.Max(0.08f, worldSize.x - inset * 2f);
            float colH = Mathf.Max(0.08f, worldSize.y - inset * 2f);

            if (Renderer != null && themedSprite != null && themedSprite.border.sqrMagnitude > 0f)
            {
                Renderer.sprite = themedSprite;
                Renderer.drawMode = SpriteDrawMode.Sliced;
                Renderer.size = worldSize;
                Renderer.color = Color.white;
                transform.localScale = Vector3.one;
                if (Collider != null) Collider.size = new Vector2(colW, colH);
            }
            else
            {
                if (Renderer != null)
                {
                    Renderer.drawMode = SpriteDrawMode.Simple;
                    Renderer.color = fallbackTint;
                }

                transform.localScale = new Vector3(worldSize.x, worldSize.y, 1f);
                if (Collider != null)
                {
                    Collider.size = new Vector2(colW / Mathf.Max(0.08f, worldSize.x), colH / Mathf.Max(0.08f, worldSize.y));
                }
            }

            if (Movement != null)
            {
                if (driftSpeed > 0.001f && driftAmplitude > 0.001f || blinkPeriod > 0.5f || Mathf.Abs(rotationSpeedDeg) > 0.5f)
                {
                    Movement.Configure(
                        transform.localPosition,
                        driftSpeed,
                        driftAmplitude,
                        driftPhase,
                        minLocalX,
                        maxLocalX,
                        blinkPeriod,
                        blinkDutyCycle,
                        blinkPhase,
                        rotationSpeedDeg,
                        dynamicTiming);
                }
                else
                {
                    Movement.StopAndReset();
                }
            }
        }

        public void Freeze()
        {
            Movement?.FreezeInPlace();
        }

        public void ResetObstacle()
        {
            Movement?.StopAndReset();
            gameObject.SetActive(false);
        }

        private void CacheComponents()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (boxCollider == null) boxCollider = GetComponent<BoxCollider2D>();
            if (hazardTag == null) hazardTag = GetComponent<ObstacleHazard>();
            if (brickMovement == null) brickMovement = GetComponent<BrickMovement>();
        }
    }
}
