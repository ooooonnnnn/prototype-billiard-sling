using System.Collections.Generic;
using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// On level start, spawns <see cref="count"/> copies of a prefab at random points inside a
    /// rectangle, rejecting points whose clearance circle overlaps blocking colliders (obstacles,
    /// already spawned enemies) or that are too close to the player. Each enemy gets a bounded
    /// number of attempts; if none succeeds it is skipped with a warning. No waves, no respawning.
    /// </summary>
    public class EnemySpawner : MonoBehaviour
    {
        private const string PlayerTag = "Player";

        [Tooltip("Enemy prefab to spawn.")]
        [SerializeField] private GameObject enemyPrefab;

        [Tooltip("How many enemies to spawn.")]
        [SerializeField, Min(0)] private int count = 5;

        [Tooltip("Center of the spawn rectangle (world).")]
        [SerializeField] private Vector2 areaCenter = Vector2.zero;

        [Tooltip("Size of the spawn rectangle (world units). Spawn points (enemy centers) lie inside it.")]
        [SerializeField] private Vector2 areaSize = new Vector2(15f, 8f);

        [Tooltip("A spawn point is rejected if a circle of this radius there overlaps a blocking collider.")]
        [SerializeField, Min(0f)] private float clearanceRadius = 0.6f;

        [Tooltip("Minimum distance from the player's position.")]
        [SerializeField, Min(0f)] private float minPlayerDistance = 3f;

        [Tooltip("Random points tried per enemy before giving up on it.")]
        [SerializeField, Min(1)] private int maxAttemptsPerEnemy = 30;

        [Tooltip("Layers a spawn point must not overlap. Nothing = \"Obstacle\" + \"Enemy\".")]
        [SerializeField] private LayerMask blockingMask;

        private readonly List<GameObject> spawned = new List<GameObject>();
        private readonly List<Collider2D> overlaps = new List<Collider2D>();

        public IReadOnlyList<GameObject> Spawned => spawned;
        public float ClearanceRadius => clearanceRadius;
        public float MinPlayerDistance => minPlayerDistance;

        /// <summary>Sets what and where to spawn. Call before Start (used by tests).</summary>
        public void Configure(GameObject prefab, int enemyCount, Vector2 center, Vector2 size)
        {
            enemyPrefab = prefab;
            count = enemyCount;
            areaCenter = center;
            areaSize = size;
        }

        private void Start() => SpawnAll();

        private void SpawnAll()
        {
            if (enemyPrefab == null)
            {
                Debug.LogWarning("EnemySpawner: no enemy prefab assigned.", this);
                return;
            }

            ContactFilter2D filter = EnemyLayers.Filter(
                EnemyLayers.OrDefault(blockingMask, EnemyLayers.Obstacle, EnemyLayers.Enemy));
            GameObject player = GameObject.FindWithTag(PlayerTag);

            for (int n = 0; n < count; n++)
            {
                if (TryFindPoint(filter, player, out Vector2 point))
                {
                    spawned.Add(Instantiate(enemyPrefab, point, Quaternion.identity));
                    Physics2D.SyncTransforms();
                }
                else
                {
                    Debug.LogWarning($"EnemySpawner: no free spot for enemy {n + 1}/{count} after {maxAttemptsPerEnemy} attempts.", this);
                }
            }
        }

        private bool TryFindPoint(ContactFilter2D filter, GameObject player, out Vector2 point)
        {
            Vector2 half = areaSize * 0.5f;
            for (int attempt = 0; attempt < maxAttemptsPerEnemy; attempt++)
            {
                point = areaCenter + new Vector2(Random.Range(-half.x, half.x), Random.Range(-half.y, half.y));

                if (player != null && Vector2.Distance(point, player.transform.position) < minPlayerDistance)
                    continue;
                if (Physics2D.OverlapCircle(point, clearanceRadius, filter, overlaps) > 0)
                    continue;
                return true;
            }
            point = default;
            return false;
        }
    }
}
