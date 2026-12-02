using UnityEngine;

namespace AmazingBricks
{
    public class ObstacleHazard : MonoBehaviour
    {
        public bool isSmallBrick;
    }

    [RequireComponent(typeof(BoxCollider2D))]
    public class ObstacleGateScoreZone : MonoBehaviour
    {
        public ObstacleGate ParentGate { get; private set; }

        public void Bind(ObstacleGate gate)
        {
            ParentGate = gate;
        }
    }

    public struct SmallBrickLayout
    {
        public bool active;
        public Vector2 localPosition;
        public float size;
        public float driftSpeed;
        public float driftAmplitude;
        public float driftPhase;
        public float minLocalX;
        public float maxLocalX;
        /// <summary>Disappearing brick cycle in seconds (0 = always solid). Unlocked at Level 35.</summary>
        public float blinkPeriod;
        /// <summary>Fraction of blinkPeriod spent solid (e.g. 0.58).</summary>
        public float blinkDutyCycle;
        public float blinkPhase;
        /// <summary>Rotation speed around Z in degrees/sec (0 = static angle). Unlocked at Level 45.</summary>
        public float rotationSpeedDeg;
        /// <summary>True at Master (Score 100+): smooth dual-harmonic timing inside validated bounds.</summary>
        public bool dynamicTiming;
        /// <summary>Optional sprite theme override: 0 = match gate colour, 2 = small blue square obstacle (Score 10+).</summary>
        public int themeIndexOverride;

        /// <summary>Conservative half-extent used by corridor/collision checks (circumscribed when rotating).</summary>
        public float EffectiveHalfExtent => rotationSpeedDeg != 0f ? size * 0.70710678f : size * 0.5f;
    }

    public struct GateLayout
    {
        public int gateId;
        public int gateIndex;
        public int patternIndex;
        public int arrangementSignature;
        public string arrangementName;
        public float worldY;
        public float playfieldHalfWidth;
        public float gapCenterX;
        public float gapWidth;
        public float barHeight;
        /// <summary>Optional independent left/right bar heights (0 = use barHeight).</summary>
        public float leftBarHeight;
        public float rightBarHeight;
        /// <summary>Vertical offset of the left and right horizontal bars relative to worldY.</summary>
        public float leftBarOffsetY;
        public float rightBarOffsetY;
        /// <summary>Optional flags to hide left/right edge bars for Left-only, Right-only, or Center-only staggered formations.</summary>
        public bool hideLeftBar;
        public bool hideRightBar;
        /// <summary>Optional 3rd horizontal center brick section creating two safe gaps (or standalone center brick).</summary>
        public bool hasCenterBar;
        public float centerBarX;
        public float centerBarWidth;
        public float centerBarOffsetY;
        public float centerBarHeight;
        /// <summary>Smooth synchronized horizontal drift for gate bars (unlocked Score 41+ Hard).</summary>
        public float barDriftSpeed;
        public float barDriftAmplitude;
        public float barDriftPhase;
        public bool barDynamicTiming;
        /// <summary>Vertical distance to the next gate (the segment the small bricks live in).</summary>
        public float segmentHeight;
        /// <summary>Gap centre of the next gate; with <see cref="gapCenterX"/> it defines the guaranteed corridor.</summary>
        public float nextGapCenterX;
        public Color color;
        public Color smallBlueColor;
        public int themeIndex;
        /// <summary>When true, renders crisp flat sharp-cornered dark muted purple bricks (original Amazing Brick look).</summary>
        public bool useFlatColor;
        public BrickPatternFamily patternFamily;
        public ObstaclePattern pattern;
        public DifficultyStage stage;
        public int level;
        public DifficultyTier tier;
        public float colliderInset;
        public SmallBrickLayout smallBrickLower;
        public SmallBrickLayout smallBrickUpper;

        public float EffectiveLeftBarHeight => leftBarHeight > 0.05f ? leftBarHeight : barHeight;
        public float EffectiveRightBarHeight => rightBarHeight > 0.05f ? rightBarHeight : barHeight;
        public float EffectiveCenterBarHeight => centerBarHeight > 0.05f ? centerBarHeight : barHeight;
        public float MaxBarTopOffset => Mathf.Max(
            leftBarOffsetY + EffectiveLeftBarHeight * 0.5f,
            Mathf.Max(rightBarOffsetY + EffectiveRightBarHeight * 0.5f,
                hasCenterBar ? centerBarOffsetY + EffectiveCenterBarHeight * 0.5f : barHeight * 0.5f));
        public float MinBarBottomOffset => Mathf.Min(
            leftBarOffsetY - EffectiveLeftBarHeight * 0.5f,
            Mathf.Min(rightBarOffsetY - EffectiveRightBarHeight * 0.5f,
                hasCenterBar ? centerBarOffsetY - EffectiveCenterBarHeight * 0.5f : -barHeight * 0.5f));
    }

    public class ObstacleGate : MonoBehaviour
    {
        [SerializeField] private Transform leftBar;
        [SerializeField] private Transform rightBar;
        [SerializeField] private Transform centerBar;
        [SerializeField] private Transform smallBrickLower;
        [SerializeField] private Transform smallBrickUpper;
        [SerializeField] private ObstacleGateScoreZone scoreZone;
        [SerializeField] private Sprite[] themedBrickSprites;
        [SerializeField] private Sprite flatSquareSprite;

        private SpriteRenderer _leftBarRenderer;
        private SpriteRenderer _rightBarRenderer;
        private SpriteRenderer _centerBarRenderer;
        private SpriteRenderer _lowerBrickRenderer;
        private SpriteRenderer _upperBrickRenderer;
        private BoxCollider2D _leftBarCollider;
        private BoxCollider2D _rightBarCollider;
        private BoxCollider2D _centerBarCollider;
        private BoxCollider2D _lowerBrickCollider;
        private BoxCollider2D _upperBrickCollider;
        private ObstacleMovement _leftBarMovement;
        private ObstacleMovement _rightBarMovement;
        private ObstacleMovement _centerBarMovement;
        private ObstacleMovement _lowerBrickMovement;
        private ObstacleMovement _upperBrickMovement;
        private BoxCollider2D _scoreZoneCollider;

        public int GateId { get; private set; }
        public float WorldY => transform.position.y;
        public bool HasBeenScored { get; private set; }
        public GateLayout Layout { get; private set; }

        public void BuildParts(Sprite squareSprite, Sprite[] themedSprites = null)
        {
            flatSquareSprite = squareSprite;
            themedBrickSprites = themedSprites;

            if (leftBar == null) leftBar = CreateObstacleBlock("LeftBar", squareSprite, false, true).transform;
            if (rightBar == null) rightBar = CreateObstacleBlock("RightBar", squareSprite, false, true).transform;
            if (centerBar == null) centerBar = CreateObstacleBlock("CenterBar", squareSprite, false, true).transform;
            if (smallBrickLower == null) smallBrickLower = CreateObstacleBlock("SmallBrickLower", squareSprite, true, true).transform;
            if (smallBrickUpper == null) smallBrickUpper = CreateObstacleBlock("SmallBrickUpper", squareSprite, true, true).transform;

            if (scoreZone == null)
            {
                GameObject zoneObj = new GameObject("ScoreZone");
                zoneObj.transform.SetParent(transform, false);
                BoxCollider2D col = zoneObj.AddComponent<BoxCollider2D>();
                col.isTrigger = true;
                scoreZone = zoneObj.AddComponent<ObstacleGateScoreZone>();
            }

            CacheComponents();
            if (centerBar != null) centerBar.gameObject.SetActive(false);
            scoreZone.Bind(this);
        }

        private GameObject CreateObstacleBlock(string objectName, Sprite squareSprite, bool isSmallBrick, bool addMovement)
        {
            GameObject go = new GameObject(objectName);
            go.transform.SetParent(transform, false);

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = squareSprite;
            sr.sortingOrder = 1;

            BoxCollider2D col = go.AddComponent<BoxCollider2D>();
            col.size = Vector2.one;

            // Kinematic Rigidbody2D sleeps when static (zero Android CPU) and moves cleanly via FixedUpdate MovePosition
            // when drift is active (preventing Box2D static collider tree rebuilds and ensuring reliable continuous hits).
            Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.sleepMode = RigidbodySleepMode2D.StartAsleep;
            rb.interpolation = RigidbodyInterpolation2D.None;

            ObstacleHazard hazard = go.AddComponent<ObstacleHazard>();
            hazard.isSmallBrick = isSmallBrick;

            if (addMovement)
            {
                go.AddComponent<ObstacleMovement>();
            }

            return go;
        }

        private void CacheComponents()
        {
            _leftBarRenderer = leftBar != null ? leftBar.GetComponent<SpriteRenderer>() : null;
            _rightBarRenderer = rightBar != null ? rightBar.GetComponent<SpriteRenderer>() : null;
            _centerBarRenderer = centerBar != null ? centerBar.GetComponent<SpriteRenderer>() : null;
            _lowerBrickRenderer = smallBrickLower != null ? smallBrickLower.GetComponent<SpriteRenderer>() : null;
            _upperBrickRenderer = smallBrickUpper != null ? smallBrickUpper.GetComponent<SpriteRenderer>() : null;
            _leftBarCollider = leftBar != null ? leftBar.GetComponent<BoxCollider2D>() : null;
            _rightBarCollider = rightBar != null ? rightBar.GetComponent<BoxCollider2D>() : null;
            _centerBarCollider = centerBar != null ? centerBar.GetComponent<BoxCollider2D>() : null;
            _lowerBrickCollider = smallBrickLower != null ? smallBrickLower.GetComponent<BoxCollider2D>() : null;
            _upperBrickCollider = smallBrickUpper != null ? smallBrickUpper.GetComponent<BoxCollider2D>() : null;
            _leftBarMovement = leftBar != null ? leftBar.GetComponent<ObstacleMovement>() : null;
            _rightBarMovement = rightBar != null ? rightBar.GetComponent<ObstacleMovement>() : null;
            _centerBarMovement = centerBar != null ? centerBar.GetComponent<ObstacleMovement>() : null;
            _lowerBrickMovement = smallBrickLower != null ? smallBrickLower.GetComponent<ObstacleMovement>() : null;
            _upperBrickMovement = smallBrickUpper != null ? smallBrickUpper.GetComponent<ObstacleMovement>() : null;
            _scoreZoneCollider = scoreZone != null ? scoreZone.GetComponent<BoxCollider2D>() : null;
        }

        private Sprite ThemedSprite(int themeIndex)
        {
            if (themedBrickSprites == null || themedBrickSprites.Length == 0) return null;
            return themedBrickSprites[Mathf.Clamp(themeIndex, 0, themedBrickSprites.Length - 1)];
        }

        /// <summary>
        /// Sizes a block. Bordered (9-slice) brick sprites render in Sliced mode so their rounded corners
        /// and bevel never stretch; plain sprites fall back to transform scaling with a colour tint.
        /// </summary>
        private static void SizeBlock(Transform block, SpriteRenderer renderer, BoxCollider2D col, Sprite flatSprite, Sprite themed, bool useFlatColor, Color tint, Vector2 size, float inset)
        {
            float colW = Mathf.Max(0.08f, size.x - inset * 2f);
            float colH = Mathf.Max(0.08f, size.y - inset * 2f);

            if (!useFlatColor && renderer != null && themed != null && themed.border.sqrMagnitude > 0f)
            {
                renderer.sprite = themed;
                renderer.drawMode = SpriteDrawMode.Sliced;
                renderer.size = size;
                renderer.color = Color.white;
                block.localScale = Vector3.one;
                if (col != null) col.size = new Vector2(colW, colH);
            }
            else
            {
                if (renderer != null)
                {
                    if (flatSprite != null) renderer.sprite = flatSprite;
                    renderer.drawMode = SpriteDrawMode.Simple;
                    renderer.color = tint;
                }

                block.localScale = new Vector3(size.x, size.y, 1f);
                if (col != null) col.size = new Vector2(colW / Mathf.Max(0.08f, size.x), colH / Mathf.Max(0.08f, size.y));
            }
        }

        public void Configure(GateLayout layout)
        {
            CacheComponents();
            if (scoreZone != null)
            {
                scoreZone.Bind(this);
            }

            GateId = layout.gateId;
            Layout = layout;
            HasBeenScored = false;
            transform.position = new Vector3(0f, layout.worldY, 0f);

            float halfWidth = layout.playfieldHalfWidth;
            float gapHalf = layout.gapWidth * 0.5f;
            float gapLeft = layout.gapCenterX - gapHalf;
            float gapRight = layout.gapCenterX + gapHalf;

            // Extend bars well past the playfield and live camera edges so portrait phones, tablets,
            // and wide desktop/editor Free Aspect views never show cut-off ends.
            float visibleHalfWidth = halfWidth;
            Camera mainCam = Camera.main;
            if (mainCam != null && mainCam.orthographic)
            {
                visibleHalfWidth = Mathf.Max(visibleHalfWidth, mainCam.orthographicSize * mainCam.aspect);
            }
            float edgeOvershoot = Mathf.Max(24.0f, visibleHalfWidth - halfWidth + 8.0f);
            bool flatVisuals = layout.useFlatColor;
            Sprite themed = flatVisuals ? null : ThemedSprite(layout.themeIndex);
            Color obstacleTint = layout.color.a > 0.01f ? layout.color : BrickPatternConfig.DefaultObstaclePurple;

            float inset = Mathf.Clamp(layout.colliderInset, 0f, 0.08f);
            float leftH = layout.EffectiveLeftBarHeight;
            float rightH = layout.EffectiveRightBarHeight;
            bool moveBars = layout.barDriftSpeed > 0.001f && layout.barDriftAmplitude > 0.001f;

            // For 3-section gates (LeftBar + CenterBar + RightBar), the outer bars open wide around both passages
            // while CenterBar splits the middle into two clear gaps (primary corridor + secondary gap).
            float leftGapEdge = gapLeft;
            float rightGapEdge = gapRight;
            if (layout.hasCenterBar && layout.centerBarWidth > 0.1f)
            {
                float cLeft = layout.centerBarX - layout.centerBarWidth * 0.5f;
                float cRight = layout.centerBarX + layout.centerBarWidth * 0.5f;
                // Primary gap is on one side of CenterBar; open the opposite side bar wide enough for a second safe gap.
                if (layout.gapCenterX < layout.centerBarX)
                {
                    leftGapEdge = gapLeft;
                    rightGapEdge = Mathf.Min(halfWidth - 0.35f, Mathf.Max(gapRight, cRight + Mathf.Max(1.35f, layout.gapWidth * 0.52f)));
                }
                else
                {
                    leftGapEdge = Mathf.Max(-halfWidth + 0.35f, Mathf.Min(gapLeft, cLeft - Mathf.Max(1.35f, layout.gapWidth * 0.52f)));
                    rightGapEdge = gapRight;
                }
            }

            float leftOuterEdge = -halfWidth - edgeOvershoot;
            float leftWidth = Mathf.Max(0.1f, leftGapEdge - leftOuterEdge);
            bool showLeft = !layout.hideLeftBar;
            if (leftBar != null)
            {
                leftBar.gameObject.SetActive(showLeft);
                if (showLeft)
                {
                    Vector3 leftOrigin = new Vector3(leftOuterEdge + leftWidth * 0.5f, layout.leftBarOffsetY, 0f);
                    leftBar.localPosition = leftOrigin;
                    SizeBlock(leftBar, _leftBarRenderer, _leftBarCollider, flatSquareSprite, themed, flatVisuals, obstacleTint, new Vector2(leftWidth, leftH), inset);
                    ConfigureBarMovement(_leftBarMovement, leftOrigin, moveBars, layout);
                }
                else
                {
                    _leftBarMovement?.StopAndReset();
                }
            }

            float rightOuterEdge = halfWidth + edgeOvershoot;
            float rightWidth = Mathf.Max(0.1f, rightOuterEdge - rightGapEdge);
            bool showRight = !layout.hideRightBar;
            if (rightBar != null)
            {
                rightBar.gameObject.SetActive(showRight);
                if (showRight)
                {
                    Vector3 rightOrigin = new Vector3(rightGapEdge + rightWidth * 0.5f, layout.rightBarOffsetY, 0f);
                    rightBar.localPosition = rightOrigin;
                    SizeBlock(rightBar, _rightBarRenderer, _rightBarCollider, flatSquareSprite, themed, flatVisuals, obstacleTint, new Vector2(rightWidth, rightH), inset);
                    ConfigureBarMovement(_rightBarMovement, rightOrigin, moveBars, layout);
                }
                else
                {
                    _rightBarMovement?.StopAndReset();
                }
            }

            if (centerBar != null)
            {
                bool showCenter = layout.hasCenterBar && layout.centerBarWidth > 0.1f;
                centerBar.gameObject.SetActive(showCenter);
                if (showCenter)
                {
                    float centerH = layout.EffectiveCenterBarHeight;
                    Vector3 centerOrigin = new Vector3(layout.centerBarX, layout.centerBarOffsetY, 0f);
                    centerBar.localPosition = centerOrigin;
                    SizeBlock(centerBar, _centerBarRenderer, _centerBarCollider, flatSquareSprite, themed, flatVisuals, obstacleTint,
                        new Vector2(layout.centerBarWidth, centerH), inset);
                    ConfigureBarMovement(_centerBarMovement, centerOrigin, moveBars, layout);
                }
                else if (_centerBarMovement != null)
                {
                    _centerBarMovement.StopAndReset();
                }
            }

            Color blueColor = flatVisuals
                ? obstacleTint
                : (layout.smallBlueColor.a > 0.01f ? layout.smallBlueColor : obstacleTint);
            ConfigureSmallBrick(smallBrickLower, _lowerBrickRenderer, _lowerBrickCollider, _lowerBrickMovement,
                layout.smallBrickLower, obstacleTint, blueColor, themed, flatVisuals, inset);
            ConfigureSmallBrick(smallBrickUpper, _upperBrickRenderer, _upperBrickCollider, _upperBrickMovement,
                layout.smallBrickUpper, obstacleTint, blueColor, themed, flatVisuals, inset);

            if (scoreZone != null && _scoreZoneCollider != null)
            {
                scoreZone.transform.localPosition = new Vector3(0f, layout.MaxBarTopOffset + 0.12f, 0f);
                _scoreZoneCollider.size = new Vector2(halfWidth * 2.2f, 0.28f);
                scoreZone.gameObject.SetActive(true);
            }

            Physics2D.SyncTransforms();
        }

        private static void ConfigureBarMovement(ObstacleMovement movement, Vector3 origin, bool enabled, in GateLayout layout)
        {
            if (movement == null) return;
            if (!enabled)
            {
                movement.StopAndReset();
                movement.SyncStaticBodyPosition();
                return;
            }

            movement.ConfigureBehaviors(
                origin,
                layout.barDriftSpeed,
                layout.barDriftAmplitude,
                layout.barDriftPhase,
                origin.x - layout.barDriftAmplitude,
                origin.x + layout.barDriftAmplitude,
                0f, 0.6f, 0f, 0f,
                layout.barDynamicTiming);
        }

        private void ConfigureSmallBrick(
            Transform brickTransform,
            SpriteRenderer renderer,
            BoxCollider2D col,
            ObstacleMovement movement,
            SmallBrickLayout brickLayout,
            Color gateColor,
            Color blueColor,
            Sprite gateThemed,
            bool flatVisuals,
            float inset)
        {
            if (brickTransform == null)
            {
                return;
            }

            brickTransform.gameObject.SetActive(brickLayout.active);
            if (!brickLayout.active)
            {
                if (movement != null) movement.StopAndReset();
                return;
            }

            bool isBlueSquare = !flatVisuals && brickLayout.themeIndexOverride == 2;
            Sprite brickSprite = flatVisuals
                ? null
                : (isBlueSquare && themedBrickSprites != null && themedBrickSprites.Length > 2
                    ? themedBrickSprites[2]
                    : (brickLayout.themeIndexOverride > 0 ? ThemedSprite(brickLayout.themeIndexOverride) : gateThemed));
            Color brickTint = isBlueSquare ? blueColor : gateColor;

            brickTransform.localPosition = new Vector3(brickLayout.localPosition.x, brickLayout.localPosition.y, 0f);
            SizeBlock(brickTransform, renderer, col, flatSquareSprite, brickSprite, flatVisuals, brickTint, new Vector2(brickLayout.size, brickLayout.size), inset);

            if (movement != null)
            {
                movement.ConfigureBehaviors(
                    brickTransform.localPosition,
                    brickLayout.driftSpeed,
                    brickLayout.driftAmplitude,
                    brickLayout.driftPhase,
                    brickLayout.minLocalX,
                    brickLayout.maxLocalX,
                    brickLayout.blinkPeriod,
                    brickLayout.blinkDutyCycle,
                    brickLayout.blinkPhase,
                    brickLayout.rotationSpeedDeg,
                    brickLayout.dynamicTiming);
            }
        }

        public void FreezeObstacles()
        {
            _leftBarMovement?.FreezeInPlace();
            _rightBarMovement?.FreezeInPlace();
            _centerBarMovement?.FreezeInPlace();
            _lowerBrickMovement?.FreezeInPlace();
            _upperBrickMovement?.FreezeInPlace();
        }

        public bool TryConsumeScore()
        {
            if (HasBeenScored)
            {
                return false;
            }

            HasBeenScored = true;
            if (scoreZone != null)
            {
                scoreZone.gameObject.SetActive(false);
            }
            return true;
        }
    }
}
