using System.Collections.Generic;
using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Local steering toward the player on a Rigidbody2D: seek, plus obstacle avoidance by circle
    /// casting candidate directions fanned out around the seek direction (first clear one wins,
    /// sticking to the side that worked last), plus separation from nearby enemies. No pathfinding.
    /// Disable the component to stop driving the body.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class EnemyMovement : MonoBehaviour
    {
        private const string PlayerTag = "Player";

        [Tooltip("Top steering speed in world units per second.")]
        [SerializeField, Min(0f)] private float maxSpeed = 3f;

        [Tooltip("Maximum change of velocity per second (units/s^2).")]
        [SerializeField, Min(0f)] private float acceleration = 20f;

        [Header("Obstacle avoidance")]
        [Tooltip("How far ahead (units) a direction must be clear.")]
        [SerializeField, Min(0.01f)] private float lookAhead = 1.5f;

        [Tooltip("Radius of the probe circle cast. Slightly smaller than the collider so things merely touching it don't block.")]
        [SerializeField, Min(0.01f)] private float probeRadius = 0.45f;

        [Tooltip("Angle between candidate directions, degrees.")]
        [SerializeField, Range(1f, 90f)] private float angleStep = 20f;

        [Tooltip("Largest deviation from the straight line to the player that is tried, degrees.")]
        [SerializeField, Range(0f, 180f)] private float maxAvoidAngle = 160f;

        [Tooltip("Layers to steer around. Nothing = \"Obstacle\" + \"Enemy\".")]
        [SerializeField] private LayerMask avoidMask;

        [Header("Separation")]
        [Tooltip("Enemies closer than this (center to collider center) push each other apart.")]
        [SerializeField, Min(0f)] private float separationRadius = 1.2f;

        [Tooltip("Strength of separation relative to the seek direction (1 = equal).")]
        [SerializeField, Min(0f)] private float separationWeight = 1f;

        [Tooltip("Layers that count as other enemies for separation. Nothing = \"Enemy\".")]
        [SerializeField] private LayerMask enemyMask;

        [Tooltip("What to chase. Empty = the object tagged \"Player\".")]
        [SerializeField] private Transform target;

        private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();
        private readonly List<Collider2D> overlaps = new List<Collider2D>();
        private Rigidbody2D body;
        private ContactFilter2D avoidFilter;
        private ContactFilter2D enemyFilter;
        private float sideSign = 1f;

        public float MaxSpeed => maxSpeed;

        public Transform Target
        {
            get => target;
            set => target = value;
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            avoidFilter = EnemyLayers.Filter(EnemyLayers.OrDefault(avoidMask, EnemyLayers.Obstacle, EnemyLayers.Enemy));
            enemyFilter = EnemyLayers.Filter(EnemyLayers.OrDefault(enemyMask, EnemyLayers.Enemy));
        }

        private void FixedUpdate()
        {
            if (target == null)
            {
                GameObject player = GameObject.FindWithTag(PlayerTag);
                if (player == null)
                    return;
                target = player.transform;
            }

            Vector2 toTarget = (Vector2)target.position - body.position;
            float distance = toTarget.magnitude;

            Vector2 desired = Vector2.zero;
            if (distance > 0.01f)
                desired = ChooseDirection(toTarget / distance, Mathf.Min(lookAhead, distance));
            desired += Separation() * separationWeight;
            Vector2 desiredVelocity = Vector2.ClampMagnitude(desired, 1f) * maxSpeed;

            Vector2 deltaV = Vector2.ClampMagnitude(desiredVelocity - body.linearVelocity,
                acceleration * Time.fixedDeltaTime);
            body.AddForce(deltaV * body.mass, ForceMode2D.Impulse);
        }

        private Vector2 ChooseDirection(Vector2 seek, float castDistance)
        {
            Vector2 best = seek;
            float bestClearance = -1f;
            int steps = Mathf.FloorToInt(maxAvoidAngle / angleStep);

            for (int i = 0; i <= steps; i++)
            {
                for (int side = 0; side < (i == 0 ? 1 : 2); side++)
                {
                    float sign = side == 0 ? sideSign : -sideSign;
                    Vector2 direction = Rotate(seek, i * angleStep * sign);
                    float clearance = Clearance(direction, castDistance);
                    if (clearance >= castDistance)
                    {
                        if (i > 0)
                            sideSign = sign;
                        return direction;
                    }
                    if (clearance > bestClearance)
                    {
                        bestClearance = clearance;
                        best = direction;
                    }
                }
            }
            return best;
        }

        private float Clearance(Vector2 direction, float castDistance)
        {
            int count = Physics2D.CircleCast(body.position, probeRadius, direction, avoidFilter, hits, castDistance);
            float nearest = castDistance;
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = hits[i];
                // Skip our own colliders and anything the probe already overlaps at the start.
                if (hit.rigidbody == body || hit.distance <= 0f)
                    continue;
                nearest = Mathf.Min(nearest, hit.distance);
            }
            return nearest;
        }

        private Vector2 Separation()
        {
            if (separationRadius <= 0f)
                return Vector2.zero;

            Vector2 push = Vector2.zero;
            int count = Physics2D.OverlapCircle(body.position, separationRadius, enemyFilter, overlaps);
            for (int i = 0; i < count; i++)
            {
                Collider2D other = overlaps[i];
                if (other.attachedRigidbody == body)
                    continue;
                Vector2 away = body.position - (Vector2)other.bounds.center;
                float d = away.magnitude;
                if (d < 1e-4f || d >= separationRadius)
                    continue;
                push += away / d * (1f - d / separationRadius);
            }
            return push;
        }

        private static Vector2 Rotate(Vector2 v, float degrees)
        {
            float rad = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
            return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
        }
    }
}
