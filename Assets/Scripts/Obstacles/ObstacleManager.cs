using System.Collections.Generic;
using UnityEngine;

namespace AmazingBricks
{
    public class ObstacleManager : MonoBehaviour
    {
        [SerializeField] private GameConfig config;
        [SerializeField] private ObstacleSpawner spawner;

        private readonly List<ObstacleGate> _activeGates = new List<ObstacleGate>();
        private DifficultyManager _difficultyManager;
        private CameraFollow _cameraFollow;
        private Transform _playerTransform;
        private bool _spawningActive;

        public int ActiveGateCount => _activeGates.Count;
        public IReadOnlyList<ObstacleGate> ActiveGates => _activeGates;

        public void Initialize(
            GameConfig gameConfig,
            ObstacleSpawner obstacleSpawner,
            DifficultyManager difficultyManager,
            CameraFollow cameraFollow,
            Sprite squareSprite,
            Transform playerTransform = null)
        {
            if (gameConfig != null) config = gameConfig;
            if (obstacleSpawner != null) spawner = obstacleSpawner;
            _difficultyManager = difficultyManager;
            _cameraFollow = cameraFollow;
            _playerTransform = playerTransform;

            if (spawner != null)
            {
                spawner.Initialize(config, squareSprite, transform);
            }
        }

        public void ResetAndPrimeObstacles(bool showInitialGates, int seed = 0, bool activateSpawning = true)
        {
            ClearActiveGates();
            if (spawner != null)
            {
                spawner.ResetSpawner(seed);
            }

            _spawningActive = showInitialGates && activateSpawning;
            if (showInitialGates)
            {
                EnsureGatesSpawnedAhead();
            }
        }

        public void SetSpawningActive(bool active)
        {
            _spawningActive = active;
        }

        /// <summary>Stops spawning and freezes all active moving/blinking/rotating obstacles in place.</summary>
        public void FreezeActiveObstacles()
        {
            _spawningActive = false;
            for (int i = 0; i < _activeGates.Count; i++)
            {
                if (_activeGates[i] != null) _activeGates[i].FreezeObstacles();
            }
        }

        public void ClearActiveGates()
        {
            if (spawner != null)
            {
                for (int i = 0; i < _activeGates.Count; i++)
                {
                    spawner.ReturnToPool(_activeGates[i]);
                }
            }

            _activeGates.Clear();
        }

        private void Update()
        {
            if (!_spawningActive || spawner == null || _cameraFollow == null)
            {
                return;
            }

            EnsureGatesSpawnedAhead();
            RecycleGatesBelowCamera();
        }

        public void EnsureGatesSpawnedAhead()
        {
            if (spawner == null)
            {
                return;
            }

            float topY = _cameraFollow != null ? _cameraFollow.CameraTopY : 5.0f;
            float spawnAhead = config != null ? config.spawnAheadBuffer : 12.0f;
            float targetY = topY + spawnAhead;

            float playerY = _playerTransform != null ? _playerTransform.position.y : float.NegativeInfinity;
            int safety = 0;
            while (spawner.NextSpawnY <= targetY && safety < 20)
            {
                ObstacleGate gate = spawner.SpawnNextGate(_difficultyManager, playerY);
                _activeGates.Add(gate);
                safety++;
            }
        }

        private void RecycleGatesBelowCamera()
        {
            float bottomY = _cameraFollow != null ? _cameraFollow.CameraBottomY : -5.0f;
            float despawnBelow = config != null ? config.despawnBelowBuffer : 7.5f;
            float cutoffY = bottomY - despawnBelow;

            for (int i = _activeGates.Count - 1; i >= 0; i--)
            {
                ObstacleGate gate = _activeGates[i];
                if (gate == null || gate.WorldY < cutoffY)
                {
                    _activeGates.RemoveAt(i);
                    if (gate != null)
                    {
                        spawner.ReturnToPool(gate);
                        RecycledCount++;
                    }
                }
            }
        }

        /// <summary>Gates returned to the pool after scrolling off-screen (since initialisation).</summary>
        public int RecycledCount { get; private set; }
        public ObstacleSpawner Spawner => spawner;
    }
}
