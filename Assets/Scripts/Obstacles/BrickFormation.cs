using UnityEngine;

namespace AmazingBricks
{
    /// <summary>Six predefined procedural obstacle pattern families for original Amazing Bricks.</summary>
    public enum BrickPatternFamily
    {
        /// <summary>Long left-side horizontal brick with a clear right-side opening (+ short opposing right brick).</summary>
        LeftBrickRightOpening = 0,
        /// <summary>Long right-side horizontal brick with a clear left-side opening (+ short opposing left brick).</summary>
        RightBrickLeftOpening = 1,
        /// <summary>Opposing left and right horizontal bricks extending toward the centre with a central gap.</summary>
        OpposingCenterGap = 2,
        /// <summary>Opposing horizontal pair paired with a single prominent small square obstacle between rows.</summary>
        SingleSquareObstacle = 3,
        /// <summary>Opposing horizontal pair paired with two vertically staggered small square obstacles.</summary>
        TwoStaggeredSquares = 4,
        /// <summary>Mixed asymmetric horizontal bricks combined with multiple small square obstacles.</summary>
        MixedSquareAndHorizontal = 5
    }

    /// <summary>Staggered reference-accurate formation style placed on the virtual grid.</summary>
    public enum BrickFormationStyle
    {
        LeftHorizontal = 0,    // Single horizontal rectangular brick extending from the left (varied width)
        RightHorizontal = 1,   // Single horizontal rectangular brick extending from the right (varied width)
        CenterHorizontal = 2,  // Floating horizontal rectangular brick centered/offset in the playfield (left & right passages)
        SplitAsymmetric = 3,   // Two horizontal bricks with different widths leaving a staggered safe passage
        ThreeSection = 4       // Three separated horizontal brick sections creating two safe passages
    }

    /// <summary>Single brick placement descriptor inside a <see cref="BrickFormationData"/>.</summary>
    public struct BrickPlacementSlot
    {
        public bool active;
        public BrickObstacleType type;
        /// <summary>Local center relative to the formation root.</summary>
        public Vector2 localCenter;
        /// <summary>Visible width and consistent thickness (for horizontal bars, playfield-local width before edge extension).</summary>
        public Vector2 size;
        /// <summary>Virtual grid column start and span for placement analytics and anti-uniformity checks.</summary>
        public int startColumn;
        public int columnSpan;
        public bool anchorToLeftEdge;
        public bool anchorToRightEdge;
        /// <summary>0 = Purple, 1 = Mint, 2 = Blue.</summary>
        public int themeIndex;
        public float driftSpeed;
        public float driftAmplitude;
        public float driftPhase;
        public float minLocalX;
        public float maxLocalX;
        public float blinkPeriod;
        public float blinkDutyCycle;
        public float blinkPhase;
        public float rotationSpeedDeg;
        public bool dynamicTiming;

        public float EffectiveHalfWidth => type == BrickObstacleType.SmallSquare && rotationSpeedDeg != 0f
            ? size.x * 0.70710678f
            : size.x * 0.5f;

        public float EffectiveHalfHeight => type == BrickObstacleType.SmallSquare && rotationSpeedDeg != 0f
            ? size.y * 0.70710678f
            : size.y * 0.5f;
    }

    /// <summary>
    /// Complete virtual-grid formation produced by <see cref="BrickPatternGenerator"/> and validated by
    /// <see cref="PatternValidator"/>: up to 3 horizontal rectangular bricks + up to 2 compact small square
    /// obstacles positioned between consecutive horizontal formations.
    /// </summary>
    public struct BrickFormationData
    {
        public int formationId;
        public int formationIndex;
        public int score;
        public int level;
        public int signature;
        public BrickPatternFamily patternFamily;
        public BrickFormationStyle style;
        public bool useFlatColor;
        public float worldY;
        public float playfieldHalfWidth;
        public float verticalSpacing;
        public float horizontalThickness;
        public float safePassageCenterX;
        public float safePassageWidth;
        public float nextPassageCenterX;
        public int themeIndex;
        public float colliderInset;

        public BrickPlacementSlot leftRect;
        public BrickPlacementSlot rightRect;
        public BrickPlacementSlot centerRect;
        public BrickPlacementSlot squareLower;
        public BrickPlacementSlot squareUpper;

        public int ActiveHorizontalCount =>
            (leftRect.active ? 1 : 0) + (rightRect.active ? 1 : 0) + (centerRect.active ? 1 : 0);

        public int ActiveSquareCount =>
            (squareLower.active ? 1 : 0) + (squareUpper.active ? 1 : 0);

        public float PrimaryHorizontalWidth
        {
            get
            {
                if (centerRect.active) return centerRect.size.x;
                if (leftRect.active && !rightRect.active) return leftRect.size.x;
                if (rightRect.active && !leftRect.active) return rightRect.size.x;
                return Mathf.Max(leftRect.size.x, rightRect.size.x);
            }
        }
    }

    /// <summary>
    /// Pooled runtime formation root holding clean <see cref="BrickObstacle"/> instances (3 horizontal
    /// rectangular slots + 2 small square slots). Used directly by <see cref="BrickPoolManager"/>.
    /// </summary>
    public class BrickFormation : MonoBehaviour
    {
        [SerializeField] private BrickObstacle leftRect;
        [SerializeField] private BrickObstacle rightRect;
        [SerializeField] private BrickObstacle centerRect;
        [SerializeField] private BrickObstacle squareLower;
        [SerializeField] private BrickObstacle squareUpper;
        [SerializeField] private Sprite[] themedBrickSprites;

        public int FormationId { get; private set; }
        public float WorldY => transform.position.y;
        public BrickFormationData Data { get; private set; }

        public void BuildParts(Sprite fallbackSprite, Sprite[] pastelSprites = null)
        {
            themedBrickSprites = pastelSprites;
            if (leftRect == null) leftRect = CreatePart("LeftRectBrick", BrickObstacleType.HorizontalRectangle, fallbackSprite);
            if (rightRect == null) rightRect = CreatePart("RightRectBrick", BrickObstacleType.HorizontalRectangle, fallbackSprite);
            if (centerRect == null) centerRect = CreatePart("CenterRectBrick", BrickObstacleType.HorizontalRectangle, fallbackSprite);
            if (squareLower == null) squareLower = CreatePart("SquareBrickLower", BrickObstacleType.SmallSquare, fallbackSprite);
            if (squareUpper == null) squareUpper = CreatePart("SquareBrickUpper", BrickObstacleType.SmallSquare, fallbackSprite);
        }

        private BrickObstacle CreatePart(string partName, BrickObstacleType type, Sprite fallbackSprite)
        {
            GameObject go = new GameObject(partName);
            go.transform.SetParent(transform, false);
            BrickObstacle brick = go.AddComponent<BrickObstacle>();
            brick.Initialize(type, fallbackSprite, true);
            go.SetActive(false);
            return brick;
        }

        public void Apply(BrickFormationData data, BrickPatternConfig config)
        {
            FormationId = data.formationId;
            Data = data;
            transform.position = new Vector3(0f, data.worldY, 0f);

            float halfWidth = data.playfieldHalfWidth;
            float visibleHalfWidth = halfWidth;
            Camera mainCam = Camera.main;
            if (mainCam != null && mainCam.orthographic)
            {
                visibleHalfWidth = Mathf.Max(visibleHalfWidth, mainCam.orthographicSize * mainCam.aspect);
            }
            float edgeOvershoot = Mathf.Max(24f, visibleHalfWidth - halfWidth + 8f);

            ConfigureSlot(leftRect, data.leftRect, halfWidth, edgeOvershoot, data.colliderInset, config);
            ConfigureSlot(rightRect, data.rightRect, halfWidth, edgeOvershoot, data.colliderInset, config);
            ConfigureSlot(centerRect, data.centerRect, halfWidth, edgeOvershoot, data.colliderInset, config);
            ConfigureSlot(squareLower, data.squareLower, halfWidth, 0f, data.colliderInset, config);
            ConfigureSlot(squareUpper, data.squareUpper, halfWidth, 0f, data.colliderInset, config);
        }

        private void ConfigureSlot(
            BrickObstacle brick,
            in BrickPlacementSlot slot,
            float halfWidth,
            float edgeOvershoot,
            float inset,
            BrickPatternConfig config)
        {
            if (brick == null) return;
            if (!slot.active)
            {
                brick.ResetObstacle();
                return;
            }

            brick.gameObject.SetActive(true);
            Vector2 center = slot.localCenter;
            Vector2 size = slot.size;

            // Extend edge-anchored rectangular bricks past any viewport edge so wide/tablet views never show cut-off ends.
            if (slot.anchorToLeftEdge && edgeOvershoot > 0f)
            {
                float rightEdge = center.x + size.x * 0.5f;
                float outerLeft = -halfWidth - edgeOvershoot;
                size.x = Mathf.Max(0.1f, rightEdge - outerLeft);
                center.x = outerLeft + size.x * 0.5f;
            }
            else if (slot.anchorToRightEdge && edgeOvershoot > 0f)
            {
                float leftEdge = center.x - size.x * 0.5f;
                float outerRight = halfWidth + edgeOvershoot;
                size.x = Mathf.Max(0.1f, outerRight - leftEdge);
                center.x = leftEdge + size.x * 0.5f;
            }

            Sprite sprite = (config == null || config.useFlatMinimalistVisuals) ? null : ResolveSprite(slot.themeIndex);
            Color tint = config != null ? config.GetThemeColor(slot.themeIndex) : BrickPatternConfig.DefaultObstaclePurple;
            float minX = slot.driftAmplitude > 0.001f ? center.x - slot.driftAmplitude : slot.minLocalX;
            float maxX = slot.driftAmplitude > 0.001f ? center.x + slot.driftAmplitude : slot.maxLocalX;

            brick.Configure(
                center, size, sprite, tint, slot.themeIndex, inset,
                slot.driftSpeed, slot.driftAmplitude, slot.driftPhase,
                minX, maxX, slot.blinkPeriod, slot.blinkDutyCycle, slot.blinkPhase,
                slot.rotationSpeedDeg, slot.dynamicTiming);
        }

        private Sprite ResolveSprite(int themeIndex)
        {
            if (themedBrickSprites == null || themedBrickSprites.Length == 0) return null;
            int idx = ((themeIndex % themedBrickSprites.Length) + themedBrickSprites.Length) % themedBrickSprites.Length;
            return themedBrickSprites[idx];
        }

        public void FreezeAll()
        {
            leftRect?.Freeze();
            rightRect?.Freeze();
            centerRect?.Freeze();
            squareLower?.Freeze();
            squareUpper?.Freeze();
        }

        public void ResetFormation()
        {
            leftRect?.ResetObstacle();
            rightRect?.ResetObstacle();
            centerRect?.ResetObstacle();
            squareLower?.ResetObstacle();
            squareUpper?.ResetObstacle();
            gameObject.SetActive(false);
        }
    }
}
