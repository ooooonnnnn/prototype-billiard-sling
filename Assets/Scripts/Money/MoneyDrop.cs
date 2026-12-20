using System.Collections.Generic;
using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// A gold drop on the floor (port of the reference's gold nuggets). <see cref="Spawn"/> scatters a
    /// payout as several pieces around a point; each slides out and slows down
    /// (velocity x exp(-<see cref="drag"/> x dt)) without its centre crossing a wall, is pushed out of walls, then lies still until the
    /// centre of the object tagged "Player" is within <see cref="pickupRadius"/>: it is then credited
    /// to the <see cref="MoneyWallet"/> at once and removed.
    /// </summary>
    [DefaultExecutionOrder(20)]
    public class MoneyDrop : MonoBehaviour
    {
        private const string PlayerTag = "Player";
        private const float MovingSpeed = 0.1f / 28f; // the reference stops resolving walls below 0.1 px/s
        private const int SpawnWallPasses = 4;
        private const float CastSkin = 0.001f;

        private static readonly List<MoneyDrop> active = new List<MoneyDrop>();
        private static readonly List<Collider2D> wallHits = new List<Collider2D>();
        private static readonly List<RaycastHit2D> castHits = new List<RaycastHit2D>();
        private static Transform player;

        [Tooltip("Radius used against walls.")]
        [SerializeField, Min(0.01f)] private float radius = 0.25f;

        [Tooltip("Collected when the player's centre is within this distance.")]
        [SerializeField, Min(0f)] private float pickupRadius = 2.321f;

        [Tooltip("Distance of a new piece from the payout point: x = min, y = max.")]
        [SerializeField] private Vector2 spawnDistance = new Vector2(0.286f, 0.714f);

        [Tooltip("Speed of a new piece, away from the payout point: x = min, y = max (units/s).")]
        [SerializeField] private Vector2 spawnSpeed = new Vector2(0.893f, 2.857f);

        [Tooltip("Velocity is multiplied by exp(-drag x dt).")]
        [SerializeField, Min(0f)] private float drag = 7f;

        [Tooltip("Layers the pieces are pushed out of.")]
        [SerializeField] private LayerMask wallMask;

        private Vector2 velocity;

        /// <summary>All drops lying in the scene.</summary>
        public static IReadOnlyList<MoneyDrop> Active => active;

        public int Value { get; private set; }
        public Vector2 Velocity => velocity;
        public float PickupRadius => pickupRadius;
        public float Radius => radius;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            active.Clear();
            player = null;
        }

        /// <summary>
        /// Scatters <paramref name="amount"/> money as <paramref name="pieces"/> drops around
        /// <paramref name="position"/>: evenly spaced angles from a random phase; the first piece
        /// carries amount - pieces + 1, the others 1 (pieces is limited to the amount). A piece whose
        /// scatter offset would carry its centre into a wall stops at the wall, on the payout point's side.
        /// </summary>
        public static void Spawn(MoneyDrop prefab, Vector2 position, int amount, int pieces)
        {
            if (prefab == null || amount <= 0)
                return;
            pieces = Mathf.Clamp(pieces, 1, amount);
            float phase = Random.Range(0f, 2f * Mathf.PI);
            for (int i = 0; i < pieces; i++)
            {
                float angle = phase + i * 2f * Mathf.PI / pieces;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 offset = direction * Random.Range(prefab.spawnDistance.x, prefab.spawnDistance.y);
                Vector2 at = position + prefab.CastCentre(position, offset, out _);
                MoneyDrop drop = Instantiate(prefab, at, Quaternion.identity);
                drop.Value = i == 0 ? amount - pieces + 1 : 1;
                drop.velocity = direction * Random.Range(prefab.spawnSpeed.x, prefab.spawnSpeed.y);
                for (int pass = 0; pass < SpawnWallPasses; pass++)
                    if (!drop.PushOutOfWalls())
                        break;
            }
        }

        private void OnEnable() => active.Add(this);

        private void OnDisable() => active.Remove(this);

        private void Update()
        {
            float dt = Time.deltaTime;
            Vector2 position = transform.position;
            position += CastCentre(position, velocity * dt, out Vector2 normal);
            transform.position = position;
            float into = Vector2.Dot(velocity, normal);
            if (into < 0f)
                velocity -= normal * into; // slide along the wall instead of pressing into it
            velocity *= Mathf.Exp(-drag * dt);
            if (Mathf.Abs(velocity.x) + Mathf.Abs(velocity.y) > MovingSpeed)
                PushOutOfWalls();

            if (player == null)
            {
                GameObject playerObject = GameObject.FindWithTag(PlayerTag);
                player = playerObject != null ? playerObject.transform : null;
            }
            if (player != null && Vector2.Distance(player.position, transform.position) <= pickupRadius)
                Collect();
        }

        private void Collect()
        {
            MoneyWallet.Credit(Value);
            Value = 0;
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private ContactFilter2D WallFilter => EnemyLayers.Filter(EnemyLayers.OrDefault(wallMask, EnemyLayers.Obstacle));

        /// <summary>
        /// The part of <paramref name="delta"/> the centre can travel from <paramref name="from"/> before
        /// reaching a wall (a ray; walls the centre starts inside are ignored), so a piece never crosses a
        /// thin wall. <paramref name="normal"/> is the hit wall's normal, or zero.
        /// </summary>
        private Vector2 CastCentre(Vector2 from, Vector2 delta, out Vector2 normal)
        {
            normal = Vector2.zero;
            float length = delta.magnitude;
            if (length < 1e-6f)
                return delta;
            Vector2 direction = delta / length;
            int count = Physics2D.Raycast(from, direction, WallFilter, castHits, length + CastSkin);
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (castHits[i].distance <= 0f || castHits[i].distance >= nearest)
                    continue;
                nearest = castHits[i].distance;
                normal = castHits[i].normal;
            }
            if (nearest == float.MaxValue)
                return delta;
            return direction * Mathf.Min(length, Mathf.Max(0f, nearest - CastSkin));
        }

        /// <summary>Moves the drop out of overlapping walls. Returns whether it overlapped any.</summary>
        private bool PushOutOfWalls()
        {
            Vector2 position = transform.position;
            int count = Physics2D.OverlapCircle(position, radius, WallFilter, wallHits);
            for (int i = 0; i < count; i++)
            {
                Collider2D wall = wallHits[i];
                Vector2 offset = position - wall.ClosestPoint(position);
                float distance = offset.magnitude;
                if (distance > 0.0001f)
                {
                    if (distance < radius)
                        position += offset / distance * (radius - distance);
                }
                else
                {
                    // Centre inside the wall: move away from its centre, the next pass finishes the job.
                    Vector2 away = position - (Vector2)wall.bounds.center;
                    position += (away.sqrMagnitude > 0.0001f ? away.normalized : Vector2.up) * radius;
                }
            }
            transform.position = position;
            return count > 0;
        }
    }
}
