using System.Collections.Generic;
using UnityEngine;

namespace AmazingBricks
{
    /// <summary>
    /// Turns generated <see cref="GateLayout"/>s into pooled <see cref="ObstacleGate"/> objects. The pool is
    /// pre-warmed at initialisation, so no GameObjects are created or destroyed during active gameplay.
    /// </summary>
    public class ObstacleSpawner : MonoBehaviour
    {
        [SerializeField] private GameConfig config;
        [SerializeField] private BrickPatternConfig patternConfig;
        [SerializeField] private bool useReferenceGridPlacement;
        [SerializeField] private Sprite squareSprite;
        [SerializeField] private Transform obstacleContainer;
        [Tooltip("Rounded 9-slice bricks per colour band: [0] purple, [1] mint, [2] blue. Empty = flat tinted squares.")]
        [SerializeField] private Sprite[] themedBrickSprites;

        private readonly Stack<ObstacleGate> _pool = new Stack<ObstacleGate>();
        private ObstaclePatternGenerator _generator;
        private BrickPatternGenerator _gridGenerator;
        private int _runSeed;

        public float NextSpawnY => useReferenceGridPlacement && _gridGenerator != null
            ? _gridGenerator.NextFormationY
            : (_generator != null ? _generator.NextGateY : (config != null ? config.firstGateY : 2.05f));
        public int SpawnedGateCount => useReferenceGridPlacement && _gridGenerator != null
            ? _gridGenerator.FormationIndex
            : (_generator != null ? _generator.GateIndex : 0);
        public int PooledCount => _pool.Count;
        /// <summary>Total ObstacleGate objects ever created (stays constant after pre-warm in normal play).</summary>
        public int TotalCreated { get; private set; }
        public int FallbackCount => useReferenceGridPlacement && _gridGenerator != null
            ? _gridGenerator.FallbackCount
            : (_generator != null ? _generator.FallbackCount : 0);
        public int CurrentSeed => _runSeed;
        public ObstaclePatternGenerator Generator => _generator;
        public BrickPatternGenerator GridGenerator => _gridGenerator;
        public BrickPatternConfig PatternConfig => patternConfig;

        public void ConfigurePatternConfig(BrickPatternConfig brickPatternConfig, bool enableReferenceGrid = true)
        {
            patternConfig = brickPatternConfig;
            useReferenceGridPlacement = enableReferenceGrid && brickPatternConfig != null;
        }

        public void ConfigureBrickSprites(Sprite purpleBrick, Sprite mintBrick, Sprite blueBrick = null)
        {
            themedBrickSprites = blueBrick != null
                ? new[] { purpleBrick, mintBrick, blueBrick }
                : new[] { purpleBrick, mintBrick };
        }

        public void Initialize(GameConfig gameConfig, Sprite obstacleSprite, Transform container)
        {
            if (gameConfig != null) config = gameConfig;
            if (obstacleSprite != null) squareSprite = obstacleSprite;
            if (container != null) obstacleContainer = container;
            if (obstacleContainer == null) obstacleContainer = transform;

            if (useReferenceGridPlacement && patternConfig == null)
            {
                patternConfig = Resources.Load<BrickPatternConfig>(BrickPatternConfig.ResourcePath);
            }

            int seed = NewSeed();
            _generator = new ObstaclePatternGenerator(ObstaclePatternGenerator.Settings.FromConfig(config), seed);
            if (useReferenceGridPlacement && patternConfig != null)
            {
                _gridGenerator = new BrickPatternGenerator(patternConfig, config, seed);
            }
            Prewarm(config != null ? config.obstaclePoolPrewarm : 12);
            ResetSpawner();
        }

        /// <summary>Creates pooled gates up-front (call during loading, never during gameplay).</summary>
        public void Prewarm(int count)
        {
            while (_pool.Count + ActiveOutstanding < count)
            {
                ObstacleGate gate = CreateGate();
                gate.gameObject.SetActive(false);
                _pool.Push(gate);
            }
        }

        private int ActiveOutstanding => TotalCreated - _pool.Count;

        /// <param name="seed">Explicit seed for deterministic runs (tests); 0 picks a seed from config or time.</param>
        public void ResetSpawner(int seed = 0)
        {
            if (_generator == null)
            {
                _generator = new ObstaclePatternGenerator(ObstaclePatternGenerator.Settings.FromConfig(config), 1);
            }

            _runSeed = seed != 0 ? seed : NewSeed();
            _generator.Reset(_runSeed);

            if (useReferenceGridPlacement && patternConfig != null)
            {
                if (_gridGenerator == null) _gridGenerator = new BrickPatternGenerator(patternConfig, config, _runSeed);
                else _gridGenerator.Reset(_runSeed);
            }
        }

        private int NewSeed()
        {
            if (config != null && config.obstacleSeed != 0) return config.obstacleSeed;
            return System.Environment.TickCount ^ (int)(Time.realtimeSinceStartup * 1000f) | 1;
        }

        public ObstacleGate SpawnNextGate(DifficultyManager difficulty, float playerY = float.NegativeInfinity)
        {
            GateLayout layout = BuildNextGateLayout(difficulty, playerY);
            ObstacleGate gate = GetOrCreateGate();
            gate.Configure(layout);
            gate.gameObject.SetActive(true);
            return gate;
        }

        public GateLayout BuildNextGateLayout(DifficultyManager difficulty, float playerY = float.NegativeInfinity)
        {
            if (_generator == null) ResetSpawner();

            DifficultyProfile profile;
            DifficultyConfig difficultyConfig;
            if (difficulty != null)
            {
                difficultyConfig = difficulty.Difficulty;
                // Evaluate difficulty for the gate index being spawned so the curve is smooth per gate.
                int lookAhead = Mathf.Max(difficulty.CurrentScore, _generator.GateIndex);
                profile = difficulty.Evaluate(lookAhead);
            }
            else
            {
                difficultyConfig = Resources.Load<DifficultyConfig>(DifficultyConfig.ResourcePath);
                if (difficultyConfig == null) difficultyConfig = ScriptableObject.CreateInstance<DifficultyConfig>();
                profile = difficultyConfig.Evaluate(0);
            }

            if (useReferenceGridPlacement && patternConfig != null)
            {
                if (_gridGenerator == null) _gridGenerator = new BrickPatternGenerator(patternConfig, config, _runSeed != 0 ? _runSeed : 1);
                int lookAhead = difficulty != null ? Mathf.Max(difficulty.CurrentScore, _gridGenerator.FormationIndex) : _gridGenerator.FormationIndex;
                DifficultyProfile gridProfile = difficulty != null ? difficulty.Evaluate(lookAhead) : difficultyConfig.Evaluate(lookAhead);
                BrickFormationData formation = _gridGenerator.NextFormation(gridProfile, playerY);
                return BrickPatternGenerator.ToGateLayout(formation, patternConfig);
            }

            GateLayout layout = _generator.Next(profile, difficultyConfig, playerY);
            Color purple = config != null
                ? config.GetObstacleColorForGateIndex(layout.gateIndex)
                : BrickPatternConfig.DefaultObstaclePurple;
            layout.color = purple;
            layout.smallBlueColor = purple;
            layout.useFlatColor = true;
            return layout;
        }

        public void ReturnToPool(ObstacleGate gate)
        {
            if (gate == null) return;
            gate.gameObject.SetActive(false);
            _pool.Push(gate);
        }

        private ObstacleGate GetOrCreateGate()
        {
            return _pool.Count > 0 ? _pool.Pop() : CreateGate();
        }

        private ObstacleGate CreateGate()
        {
            GameObject go = new GameObject("ObstacleGate");
            go.transform.SetParent(obstacleContainer != null ? obstacleContainer : transform, false);
            ObstacleGate gate = go.AddComponent<ObstacleGate>();
            gate.BuildParts(squareSprite, themedBrickSprites);
            TotalCreated++;
            return gate;
        }
    }
}
