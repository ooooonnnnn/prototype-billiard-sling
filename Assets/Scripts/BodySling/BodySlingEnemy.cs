using System.Collections.Generic;
using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Enemy of the body sling variation: wanders harmlessly, flies when launched by the player's body
    /// or by another launched enemy, bounces off walls and knocks other enemies into chains.
    ///
    /// The motion is a custom simulation (a port of the reference game), not physics-engine contact
    /// response. Once per frame, after the player's Update, all enemies are advanced together in steps
    /// of at most <see cref="MaxStep"/> seconds and <see cref="MaxMovePerRadius"/> radii, each step
    /// resolving overlaps with Obstacle colliders and other enemies, so nothing can be skipped and the
    /// result doesn't depend on the frame rate. A hit is therefore visible in the frame it happens.
    /// The kinematic Rigidbody2D only carries the collider along for queries.
    /// Glue (sticky enemies and stuck groups) lives in BodySlingEnemy.Glue.cs.
    /// </summary>
    [DefaultExecutionOrder(10)]
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D), typeof(Health))]
    public partial class BodySlingEnemy : MonoBehaviour, IBodySlingTarget
    {
        /// <summary>Stuck: member of a glued group at rest (inert, see BodySlingEnemy.Glue.cs).</summary>
        public enum EnemyState { Wander, Launched, Stagger, Dead, Stuck }

        private const string PlayerTag = "Player";
        private const float MaxStep = 1f / 120f;
        private const float MaxMovePerRadius = 0.5f;

        // Fixed details of the reference's enemy impact.
        private const float MinSourceSpeedShare = 0.66f;
        private const float ContactDirectionWeight = 0.8f;
        private const float SourceDirectionWeight = 0.2f;
        private const float RelaunchKeptVelocity = 0.1f;
        private const float WanderDelayAfterStagger = 0.2f;

        private static readonly List<BodySlingEnemy> active = new List<BodySlingEnemy>();
        private static readonly List<Collider2D> wallHits = new List<Collider2D>();
        private static ContactFilter2D wallFilter;
        private static ContactFilter2D walkingWallFilter; // also SlowWall: blocks walking, not flying
        private static Transform player;
        private static float clock;
        private static int lastTickFrame = -1;

        [Tooltip("Shared tunables.")]
        [SerializeField] private BodySlingEnemySettings settings;

        [Tooltip("Sprite tinted when dead.")]
        [SerializeField] private SpriteRenderer spriteRenderer;

        [Tooltip("Sprite tint of a dead enemy that is still flying.")]
        [SerializeField] private Color deadColor = new Color(0.08f, 0.1f, 0.35f, 1f);

        [Tooltip("Health bar object, inactive until the first damage.")]
        [SerializeField] private GameObject healthBar;

        private readonly Dictionary<BodySlingEnemy, float> pairReadyTimes = new Dictionary<BodySlingEnemy, float>();
        private CircleCollider2D circle;
        private Health health;

        private Vector2 position;
        private Vector2 velocity;
        private float stateTime;
        private float staggerDuration;
        private Vector2 wanderPoint;
        private float wanderTimer;
        private float sidestepSide;
        private Rect? arena;
        private int enemiesHit;
        private float wallDamageReadyTime;

        /// <summary>
        /// A launched enemy (also a flying corpse) touched an Obstacle collider; raised in the step it is
        /// pushed out of it, before it bounces.
        /// </summary>
        public static event System.Action<BodySlingEnemy, Collider2D> WallTouched;

        /// <summary>All enemies in play, including launched corpses.</summary>
        public static IReadOnlyList<BodySlingEnemy> Active => active;

        public static bool AnyLaunched
        {
            get
            {
                foreach (BodySlingEnemy enemy in active)
                    if (enemy.State == EnemyState.Launched)
                        return true;
                return false;
            }
        }

        public EnemyState State { get; private set; }
        public Vector2 Position => position;
        public float Radius => circle.radius;
        public bool CanBeHit => State != EnemyState.Dead;

        /// <summary>Internal velocity; while launched the visible one is this x visibleSpeedFactor.</summary>
        public Vector2 Velocity => velocity;

        /// <summary>0 = launched by the player, 1 = launched by that enemy, and so on.</summary>
        public int ChainDepth { get; private set; }

        /// <summary>Keeps wander points inside this rectangle. Without it they are not limited.</summary>
        public void SetArena(Rect rect) => arena = rect;

        // Domain reload is off in this project, so statics survive between Play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            active.Clear();
            player = null;
            clock = 0f;
            lastTickFrame = -1;
            ResetGlueStatics();
        }

        private void Awake()
        {
            circle = GetComponent<CircleCollider2D>();
            health = GetComponent<Health>();
            health.Damaged += OnDamaged;

            position = wanderPoint = transform.position;
            sidestepSide = Random.value < 0.5f ? 1f : -1f;
        }

        private void OnEnable() => active.Add(this);

        private void OnDisable()
        {
            active.Remove(this);
            LeaveGroup();
        }

        public void HitByBody(Vector2 direction, float launchSpeed, float damage)
        {
            if (!CanBeHit)
                return;
            if (TryBurstGroup(direction))
            {
                TakeDamage(damage, true);
                return;
            }
            Launch(direction.normalized * launchSpeed, 0);
            TakeDamage(damage, true);
        }

        // ---------- simulation ----------

        /// <summary>Whichever enemy comes first in a frame advances all of them.</summary>
        private void Update()
        {
            if (lastTickFrame == Time.frameCount || Time.deltaTime <= 0f)
                return;
            lastTickFrame = Time.frameCount;
            TickAll(Time.deltaTime);
        }

        private static void TickAll(float duration)
        {
            wallFilter = EnemyLayers.Filter(LayerMask.GetMask(EnemyLayers.Obstacle));
            walkingWallFilter = EnemyLayers.Filter(LayerMask.GetMask(EnemyLayers.Obstacle, EnemyLayers.SlowWall));
            if (player == null)
            {
                GameObject playerObject = GameObject.FindWithTag(PlayerTag);
                player = playerObject != null ? playerObject.transform : null;
            }

            int steps = Mathf.Max(1, Mathf.CeilToInt(duration / MaxStep));
            for (int i = 0; i < steps; i++)
                StepAll(duration / steps);

            foreach (BodySlingEnemy enemy in active)
                enemy.transform.position = enemy.position;
            Physics2D.SyncTransforms();
        }

        private static void StepAll(float dt)
        {
            clock += dt;
            foreach (BodySlingEnemy enemy in active)
                enemy.Step(dt);
            StepGlue(dt);

            SeparateWalking();

            for (int i = active.Count - 1; i >= 0; i--)
            {
                BodySlingEnemy enemy = active[i];
                if (enemy.State != EnemyState.Dead)
                    continue;
                active.RemoveAt(i);
                enemy.LeaveGroup();
                Destroy(enemy.gameObject);
            }
        }

        private void Step(float dt)
        {
            if (InRigidGroup)
                return; // the group moves its members
            stateTime += dt;
            switch (State)
            {
                case EnemyState.Launched:
                    StepLaunched(dt);
                    break;
                case EnemyState.Wander:
                    StepWander(dt);
                    break;
                case EnemyState.Stagger:
                    velocity = Vector2.zero;
                    if (stateTime >= staggerDuration)
                    {
                        SetState(EnemyState.Wander);
                        wanderTimer = WanderDelayAfterStagger;
                    }
                    PushOutOfWalls();
                    break;
            }
        }

        private void SetState(EnemyState state)
        {
            State = state;
            stateTime = 0f;
        }

        // ---------- walking ----------

        private void StepWander(float dt)
        {
            wanderTimer -= dt;
            if (wanderTimer <= 0f || Vector2.Distance(wanderPoint, position) < settings.wanderReachedDistance)
                PickWanderPoint();

            velocity = (wanderPoint - position).normalized * settings.wanderSpeed;
            if (player != null)
                AvoidPlayer((Vector2)player.position - position);

            position += velocity * dt;
            PushOutOfWalls();
        }

        private void PickWanderPoint()
        {
            float angle = Random.Range(0f, 2f * Mathf.PI);
            float distance = Random.Range(settings.wanderDistance.x, settings.wanderDistance.y);
            wanderPoint = position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
            if (arena is Rect area)
            {
                float margin = Radius + settings.arenaMargin;
                wanderPoint.x = Mathf.Clamp(wanderPoint.x, area.xMin + margin, area.xMax - margin);
                wanderPoint.y = Mathf.Clamp(wanderPoint.y, area.yMin + margin, area.yMax - margin);
            }
            wanderTimer = Random.Range(settings.wanderInterval.x, settings.wanderInterval.y);
        }

        private void AvoidPlayer(Vector2 toPlayer)
        {
            float distance = toPlayer.magnitude;
            Vector2 direction = toPlayer.normalized;
            float near = settings.sidestepRange.x;
            float far = settings.sidestepRange.y;
            if (distance > near && distance < far)
            {
                float urgency = (far - distance) / (far - near);
                velocity += Vector2.Perpendicular(direction) * (sidestepSide * settings.sidestepSpeed * urgency);
            }
            if (distance < settings.retreatDistance)
                velocity -= direction * settings.retreatSpeed;
        }

        private static void SeparateWalking()
        {
            for (int i = 0; i < active.Count; i++)
            {
                BodySlingEnemy a = active[i];
                if (!a.IsWalking && a.State != EnemyState.Stuck)
                    continue;
                for (int j = i + 1; j < active.Count; j++)
                {
                    BodySlingEnemy b = active[j];
                    if (!b.IsWalking && (b.State != EnemyState.Stuck || !a.IsWalking))
                        continue;
                    Vector2 offset = a.position - b.position;
                    float distance = offset.magnitude;
                    float contactDistance = a.Radius + b.Radius;
                    if (distance >= contactDistance || distance < 0.0001f)
                        continue;
                    if (a.IsWalking ? TryStick(a, b) : TryStick(b, a))
                        continue;
                    Vector2 push = offset / distance * ((contactDistance - distance) * a.settings.separation);
                    if (a.State == EnemyState.Stuck)
                        b.position -= push; // a stuck group doesn't give way
                    else if (b.State == EnemyState.Stuck)
                        a.position += push;
                    else
                    {
                        a.position += push;
                        b.position -= push;
                    }
                }
            }
        }

        private bool IsWalking => State == EnemyState.Wander || State == EnemyState.Stagger;

        // ---------- walls ----------

        private void PushOutOfWalls()
        {
            int count = Physics2D.OverlapCircle(position, Radius, walkingWallFilter, wallHits);
            for (int i = 0; i < count; i++)
                if (TryGetWallContact(wallHits[i], out Vector2 normal, out float penetration))
                    position += normal * penetration;
        }

        /// <summary>Normal (away from the wall) and depth of the overlap with a wall at the current position.</summary>
        private bool TryGetWallContact(Collider2D wall, out Vector2 normal, out float penetration)
        {
            Vector2 offset = position - Physics2D.ClosestPoint(position, wall);
            float distance = offset.magnitude;
            if (distance > 0.0001f)
            {
                normal = offset / distance;
                penetration = Radius - distance;
                return penetration > 0f;
            }

            // The centre itself is inside the wall (steps are too short for that, but it can be placed there).
            ColliderDistance2D overlap = circle.Distance(position, 0f, wall,
                wall.transform.position, wall.transform.eulerAngles.z);
            normal = -overlap.normal;
            penetration = -overlap.distance;
            return overlap.isValid && penetration > 0f;
        }

        private void BounceOffWalls()
        {
            int count = Physics2D.OverlapCircle(position, Radius, wallFilter, wallHits);
            for (int i = 0; i < count; i++)
            {
                if (!TryGetWallContact(wallHits[i], out Vector2 normal, out float penetration))
                    continue;
                position += normal * penetration;
                WallTouched?.Invoke(this, wallHits[i]);

                float speedIntoWall = -Vector2.Dot(velocity, normal);
                if (speedIntoWall <= 0f)
                    continue;

                ImpactTier tier = settings.TierOf(speedIntoWall);
                if (tier != ImpactTier.None)
                {
                    BodySlingEvents.RaiseBounced();
                    if (clock >= wallDamageReadyTime)
                    {
                        TakeDamage(settings.wallDamage.For(tier), false);
                        wallDamageReadyTime = clock + settings.wallDamageCooldown;
                    }
                }
                velocity += normal * ((1f + settings.wallBounce) * speedIntoWall);
            }
        }

        // ---------- launched ----------

        private void Launch(Vector2 launchVelocity, int chainDepth)
        {
            SetState(EnemyState.Launched);
            velocity = launchVelocity;
            ChainDepth = chainDepth;
            enemiesHit = 0;
            wallDamageReadyTime = 0f;
        }

        private void StepLaunched(float dt)
        {
            velocity = Vector2.MoveTowards(velocity, Vector2.zero, settings.deceleration * dt);

            float move = velocity.magnitude * settings.visibleSpeedFactor * dt;
            int steps = Mathf.Max(1, Mathf.CeilToInt(move / (Radius * MaxMovePerRadius)));
            for (int i = 0; i < steps; i++)
            {
                position += velocity * (settings.visibleSpeedFactor * dt / steps);
                BounceOffWalls();
                HitOverlappingEnemies();
                if (InRigidGroup)
                    return; // stuck to something: the group moves it from now on
            }

            if (velocity.magnitude < settings.stopSpeed || stateTime >= settings.maxLaunchDuration)
                EndLaunch();
        }

        private void EndLaunch()
        {
            velocity = Vector2.zero;
            SetState(health.IsDead ? EnemyState.Dead : EnemyState.Stagger);
            staggerDuration = settings.postLaunchStagger;
        }

        private void HitOverlappingEnemies()
        {
            foreach (BodySlingEnemy other in active)
            {
                if (other == this || other.State == EnemyState.Dead)
                    continue;
                Vector2 offset = position - other.position;
                float distance = offset.magnitude;
                float contactDistance = Radius + other.Radius;
                if (distance >= contactDistance || distance < 0.0001f)
                    continue;
                if (TryStick(this, other))
                    return;
                if (!IsPairReady(other))
                    continue;
                Impact(other, offset / distance, contactDistance);
            }
        }

        private bool IsPairReady(BodySlingEnemy other) =>
            !pairReadyTimes.TryGetValue(other, out float readyTime) || clock >= readyTime;

        /// <summary>This launched enemy touches another one; <paramref name="normal"/> points from it to this.</summary>
        private void Impact(BodySlingEnemy other, Vector2 normal, float contactDistance)
        {
            position = other.position + normal * contactDistance;

            float closingSpeed = -Vector2.Dot(velocity - other.velocity, normal);
            ImpactTier tier = settings.TierOf(closingSpeed);
            if (tier == ImpactTier.None)
                return;

            pairReadyTimes[other] = other.pairReadyTimes[this] = clock + settings.pairCooldown;
            BodySlingEvents.RaiseBounced();

            other.Stagger(settings.impactStagger.For(tier));
            PassOnLaunch(other, normal, closingSpeed, tier);

            float multiHit = 1f + Mathf.Min(settings.maxMultiHitBonus, enemiesHit * settings.multiHitBonus);
            float damage = settings.impactDamage.For(tier);
            other.TakeDamage(damage * multiHit, true);
            enemiesHit++;
            TakeDamage(damage * settings.selfDamageRatio, false);

            Vector2 tangent = Vector2.Perpendicular(normal);
            float reboundSpeed = Mathf.Min(settings.maxChainSpeed,
                Mathf.Max(settings.minReboundSpeed, closingSpeed * settings.rebound));
            float sidewaysKeep = settings.sidewaysKeep.For(tier);
            if (Mass != other.Mass)
            {
                MassAdjustRebound(other, normal, ref reboundSpeed, ref sidewaysKeep);
                reboundSpeed = Mathf.Min(settings.maxChainSpeed, reboundSpeed);
            }
            velocity = tangent * (Vector2.Dot(velocity, tangent) * sidewaysKeep)
                       + normal * reboundSpeed;
        }

        private void PassOnLaunch(BodySlingEnemy other, Vector2 normal, float closingSpeed, ImpactTier tier)
        {
            float transfer = Mathf.Min(settings.maxTransfer, settings.transfer.For(tier) * settings.transferBoost);
            float speed = Mathf.Min(settings.maxChainSpeed,
                Mathf.Max(closingSpeed, velocity.magnitude * MinSourceSpeedShare) * transfer
                * TargetMassFactor(this, other));
            int depth = ChainDepth + 1;
            if (depth > settings.maxChainDepth || speed < settings.minChainSpeed)
                return;

            Vector2 direction = (-normal * ContactDirectionWeight
                                 + velocity.normalized * SourceDirectionWeight).normalized;
            if (other.InRigidGroup)
            {
                other.group.TakeLaunch(direction * speed, depth);
                return;
            }
            if (other.State != EnemyState.Launched)
            {
                other.Launch(direction * speed, depth);
                return;
            }

            float max = settings.maxChainSpeed;
            Vector2 redirected = other.velocity * RelaunchKeptVelocity + direction * speed;
            other.velocity = new Vector2(Mathf.Clamp(redirected.x, -max, max), Mathf.Clamp(redirected.y, -max, max));
            other.ChainDepth = Mathf.Max(other.ChainDepth, depth);
            other.stateTime = 0f;
        }

        /// <summary>Stands still for a while, unless flying. Never shortens a stagger already running.</summary>
        private void Stagger(float duration)
        {
            if (State == EnemyState.Launched || InRigidGroup)
                return;
            float remaining = State == EnemyState.Stagger ? staggerDuration - stateTime : 0f;
            SetState(EnemyState.Stagger);
            staggerDuration = Mathf.Max(duration, remaining);
        }

        // ---------- damage ----------

        /// <summary>Killed while flying it keeps flying as a corpse until it stops, otherwise it is removed at once.</summary>
        private void TakeDamage(float amount, bool scores)
        {
            if (health.IsDead || amount <= 0f)
                return;

            health.TakeDamage(amount);
            if (health.IsDead)
            {
                spriteRenderer.color = deadColor;
                if (State != EnemyState.Launched)
                    SetState(EnemyState.Dead);
            }
            if (scores)
                ScoreEvents.Gain(health.IsDead ? settings.killScore : settings.hitScore, position);
        }

        private void OnDamaged(float amount) => healthBar.SetActive(true);
    }
}
