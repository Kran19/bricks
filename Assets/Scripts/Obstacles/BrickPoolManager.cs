using System.Collections.Generic;
using UnityEngine;

namespace AmazingBricks
{
    /// <summary>
    /// Dedicated object pool manager for <see cref="BrickFormation"/> instances.
    /// Pre-warms pooled formations during initialisation so active gameplay allocates zero GameObjects.
    /// </summary>
    public class BrickPoolManager : MonoBehaviour
    {
        [SerializeField] private Transform poolContainer;
        [SerializeField] private Sprite fallbackSprite;
        [SerializeField] private Sprite[] pastelSprites;

        private readonly Stack<BrickFormation> _available = new Stack<BrickFormation>();

        public int PooledCount => _available.Count;
        public int TotalCreated { get; private set; }
        public int ActiveCount => TotalCreated - _available.Count;

        public void Initialize(Sprite squareSprite, Sprite[] themedSprites, Transform container = null, int prewarmCount = 10)
        {
            if (squareSprite != null) fallbackSprite = squareSprite;
            if (themedSprites != null && themedSprites.Length > 0) pastelSprites = themedSprites;
            poolContainer = container != null ? container : transform;
            Prewarm(Mathf.Max(0, prewarmCount));
        }

        public void Prewarm(int count)
        {
            while (TotalCreated < count)
            {
                BrickFormation formation = CreateFormation();
                formation.ResetFormation();
                _available.Push(formation);
            }
        }

        public BrickFormation Acquire(BrickFormationData data, BrickPatternConfig config)
        {
            BrickFormation formation = _available.Count > 0 ? _available.Pop() : CreateFormation();
            formation.gameObject.SetActive(true);
            formation.Apply(data, config);
            return formation;
        }

        public void Release(BrickFormation formation)
        {
            if (formation == null) return;
            formation.ResetFormation();
            _available.Push(formation);
        }

        private BrickFormation CreateFormation()
        {
            GameObject go = new GameObject($"BrickFormation_{TotalCreated:00}");
            go.transform.SetParent(poolContainer != null ? poolContainer : transform, false);
            BrickFormation formation = go.AddComponent<BrickFormation>();
            formation.BuildParts(fallbackSprite, pastelSprites);
            TotalCreated++;
            return formation;
        }
    }
}
