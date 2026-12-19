using System.Collections.Generic;
using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Keeps <see cref="targetCount"/> body sling enemies alive: fills the arena at the start, then
    /// tops it up every <see cref="refillInterval"/> seconds. Spawn points are random, clear of walls,
    /// and away from the player and the other enemies; those two distances relax from their preferred
    /// to their minimum value as more attempts fail. If no point is found, the next refill tries again.
    /// </summary>
    public class BodySlingEnemySpawner : MonoBehaviour
    {
        private const string PlayerTag = "Player";

        [Tooltip("Enemy prefab to spawn.")]
        [SerializeField] private BodySlingEnemy enemyPrefab;

        [Tooltip("Enemies alive at the start and kept alive. Flying corpses count until they are gone.")]
        [SerializeField, Min(0)] private int targetCount = 20;

        [Tooltip("Seconds between refills.")]
        [SerializeField, Min(0.02f)] private float refillInterval = 0.38f;

        [Tooltip("Most enemies spawned by one refill.")]
        [SerializeField, Min(1)] private int maxPerRefill = 9;

        [Header("Arena")]
        [Tooltip("Centre of the arena (world).")]
        [SerializeField] private Vector2 arenaCenter = Vector2.zero;

        [Tooltip("Size of the arena, i.e. between the inner edges of its walls. Enemies wander inside it.")]
        [SerializeField] private Vector2 arenaSize = new Vector2(31.43f, 19.29f);

        [Header("Spawn points")]
        [Tooltip("Smallest distance of a spawn point (enemy centre) from the arena's edge.")]
        [SerializeField, Min(0f)] private float edgeInset = 1.43f;

        [Tooltip("No wall may be within this distance of a spawn point.")]
        [SerializeField, Min(0f)] private float wallClearance = 1.07f;

        [Tooltip("Distance to the player: x = minimum, y = preferred.")]
        [SerializeField] private Vector2 playerDistance = new Vector2(3.57f, 10f);

        [Tooltip("Distance to other enemies, centre to centre: x = minimum, y = preferred.")]
        [SerializeField] private Vector2 enemyDistance = new Vector2(1.07f, 2.857f);

        [Tooltip("Random points tried per enemy, relaxing the distances from preferred to minimum.")]
        [SerializeField, Min(1)] private int maxAttempts = 1500;

        private readonly List<BodySlingEnemy> spawned = new List<BodySlingEnemy>();
        private readonly List<Collider2D> overlaps = new List<Collider2D>();
        private float refillTimer;

        public Rect Arena => new Rect(arenaCenter - arenaSize * 0.5f, arenaSize);

        /// <summary>Enemies of this spawner still in play, including flying corpses.</summary>
        public int AliveCount
        {
            get
            {
                spawned.RemoveAll(enemy => enemy == null || enemy.State == BodySlingEnemy.EnemyState.Dead);
                return spawned.Count;
            }
        }

        private void Start() => Spawn(targetCount);

        private void Update()
        {
            refillTimer += Time.deltaTime;
            if (refillTimer < refillInterval)
                return;
            refillTimer -= refillInterval;
            Spawn(Mathf.Min(maxPerRefill, targetCount - AliveCount));
        }

        private void Spawn(int count)
        {
            GameObject player = GameObject.FindWithTag(PlayerTag);
            for (int i = 0; i < count; i++)
            {
                if (!TryFindPoint(player, out Vector2 point))
                    return;
                BodySlingEnemy enemy = Instantiate(enemyPrefab, point, Quaternion.identity);
                enemy.SetArena(Arena);
                spawned.Add(enemy);
            }
        }

        private bool TryFindPoint(GameObject player, out Vector2 point)
        {
            ContactFilter2D walls = EnemyLayers.Filter(LayerMask.GetMask(EnemyLayers.Obstacle, EnemyLayers.SlowWall));
            Vector2 half = arenaSize * 0.5f - Vector2.one * edgeInset;
            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                float relax = (float)attempt / maxAttempts;
                point = arenaCenter + new Vector2(Random.Range(-half.x, half.x), Random.Range(-half.y, half.y));
                if (player != null && Vector2.Distance(point, player.transform.position)
                    < Mathf.Lerp(playerDistance.y, playerDistance.x, relax))
                    continue;
                if (IsNearEnemy(point, Mathf.Lerp(enemyDistance.y, enemyDistance.x, relax)))
                    continue;
                if (Physics2D.OverlapCircle(point, wallClearance, walls, overlaps) > 0)
                    continue;
                return true;
            }
            point = default;
            return false;
        }

        private static bool IsNearEnemy(Vector2 point, float distance)
        {
            foreach (BodySlingEnemy enemy in BodySlingEnemy.Active)
                if (Vector2.Distance(point, enemy.Position) < distance)
                    return true;
            return false;
        }
    }
}
