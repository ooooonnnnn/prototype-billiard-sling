using System.Collections.Generic;
using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Enemy of the body sling variation: wanders harmlessly, flies when launched by the player's body
    /// or knocked by another enemy, bounces off walls and knocks other enemies into chains.
    ///
    /// Moved by Unity's 2D physics engine (dynamic Rigidbody2D, mass 1): contacts between enemies are
    /// resolved by the engine (restitution from the enemy's physics material), so momentum is
    /// conserved, and the Rigidbody2D's linear damping does all the slowing down (flying, staggered,
    /// pushed or in a group alike). The script only drives the walking velocity, sets the wall bounce
    /// to <see cref="BodySlingEnemySettings.wallBounce"/> and turns contacts into game events
    /// (impact tiers, damage, score, stagger, Bounced). Nothing else sets a velocity to zero.
    /// Speeds in the settings are the reference's internal speeds; the engine works in visible
    /// speeds = internal x <see cref="BodySlingEnemySettings.visibleSpeedFactor"/>.
    /// Glue (sticky enemies and stuck groups) lives in BodySlingEnemy.Glue.cs.
    /// </summary>
    [DefaultExecutionOrder(10)]
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D), typeof(Health))]
    public partial class BodySlingEnemy : MonoBehaviour, IBodySlingTarget
    {
        /// <summary>Stuck: member of a glued group at rest (inert, see BodySlingEnemy.Glue.cs).</summary>
        public enum EnemyState { Wander, Launched, Stagger, Dead, Stuck }

        private const string PlayerTag = "Player";
        private const float WanderDelayAfterStagger = 0.2f;

        /// <summary>
        /// AI paused while fast (the Level01 enemy's rule, <see cref="Enemy.FastSpeedTolerance"/>): a staggered
        /// enemy faster than wanderSpeed + this only coasts, and its stagger time starts once it is slower.
        /// </summary>
        public const float FastSpeedTolerance = Enemy.FastSpeedTolerance;

        private static readonly List<BodySlingEnemy> active = new List<BodySlingEnemy>();
        private static Transform player;
        private static float lastSharedStepTime = -1f;
        private static int walkingContacts;
        private static int flyingContacts;
        private static int obstacleLayer = -1;
        private static int nextSerial;

        [Tooltip("Shared tunables.")]
        [SerializeField] private BodySlingEnemySettings settings;

        [Tooltip("Sprite tinted when dead.")]
        [SerializeField] private SpriteRenderer spriteRenderer;

        [Tooltip("Sprite tint of a dead enemy that is still flying.")]
        [SerializeField] private Color deadColor = new Color(0.08f, 0.1f, 0.35f, 1f);

        [Tooltip("Health bar object, inactive until the first damage.")]
        [SerializeField] private GameObject healthBar;

        private readonly Dictionary<BodySlingEnemy, float> pairReadyTimes = new Dictionary<BodySlingEnemy, float>();
        private int serial; // orders a pair, so its contact is handled once
        private Rigidbody2D body;
        private CircleCollider2D circle;
        private Health health;

        /// <summary>Velocity before the current physics step (after this script's own changes).</summary>
        private Vector2 lastVelocity;
        private float stateTime;
        private float staggerDuration;
        private Vector2 wanderPoint;
        private float wanderTimer;
        private float sidestepSide;
        private Rect? arena;
        private int enemiesHit;
        private float wallDamageReadyTime;

        /// <summary>
        /// A launched enemy (also a flying corpse or a member of a flying group) touched an Obstacle
        /// collider; raised from the physics contact, before the wall damage.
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

        /// <summary>Physics position (in a rigid group: on the group's compound body).</summary>
        public Vector2 Position => InCompoundBody
            ? group.Body.position + (Vector2)groupCollider.transform.localPosition
            : body.position;
        public float Radius => circle.radius;
        public bool CanBeHit => State != EnemyState.Dead;

        /// <summary>Velocity of the body, or of the group's compound body (visible units/s).</summary>
        public Vector2 Velocity => InCompoundBody ? group.Body.linearVelocity : body.linearVelocity;

        // The compound body and the member collider can already be gone while a scene unloads.
        private bool InCompoundBody => groupCollider != null && group != null && group.Body != null;

        /// <summary>0 = launched by the player, 1 = knocked by an enemy that was, and so on (no limit).</summary>
        public int ChainDepth { get; private set; }

        /// <summary>Keeps wander points inside this rectangle. Without it they are not limited.</summary>
        public void SetArena(Rect rect) => arena = rect;

        private float VisibleStopSpeed => settings.stopSpeed * settings.visibleSpeedFactor;

        // Domain reload is off in this project, so statics survive between Play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            active.Clear();
            player = null;
            lastSharedStepTime = -1f;
            obstacleLayer = -1;
            ResetGlueStatics();
        }

        private void Awake()
        {
            serial = nextSerial++;
            body = GetComponent<Rigidbody2D>();
            circle = GetComponent<CircleCollider2D>();
            health = GetComponent<Health>();
            health.Damaged += OnDamaged;

            if (obstacleLayer < 0)
            {
                obstacleLayer = LayerMask.NameToLayer(EnemyLayers.Obstacle);
                flyingContacts = LayerMask.GetMask(EnemyLayers.Enemy, EnemyLayers.Obstacle);
                walkingContacts = flyingContacts | LayerMask.GetMask(EnemyLayers.SlowWall);
            }
            SetFlyingContacts(false);

            wanderPoint = transform.position;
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
            Launch(direction.normalized * (launchSpeed * settings.visibleSpeedFactor), 0);
            TakeDamage(damage, true);
        }

        // ---------- per physics step ----------

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (lastSharedStepTime != Time.fixedTime)
            {
                // Whichever enemy comes first in a physics step does the shared work.
                lastSharedStepTime = Time.fixedTime;
                if (player == null)
                {
                    GameObject playerObject = GameObject.FindWithTag(PlayerTag);
                    player = playerObject != null ? playerObject.transform : null;
                }
                StepGlue(dt);
            }

            if (State != EnemyState.Dead && !InRigidGroup)
                Step(dt);
            lastVelocity = Velocity;
        }

        /// <summary>In a rigid group the own body is off: follow the (interpolated) group collider.</summary>
        private void LateUpdate()
        {
            if (groupCollider != null)
                transform.position = groupCollider.transform.position;
        }

        private void Step(float dt)
        {
            stateTime += dt;
            switch (State)
            {
                case EnemyState.Launched:
                    // The damping slows it; the flight (tiers, impacts, slow walls passed) ends below the stop speed.
                    if (body.linearVelocity.magnitude < VisibleStopSpeed || stateTime >= settings.maxLaunchDuration)
                        EndLaunch();
                    break;
                case EnemyState.Wander:
                    StepWander(dt);
                    break;
                case EnemyState.Stagger: // no steering: it keeps any speed it has, the damping slows it
                    if (body.linearVelocity.magnitude > settings.wanderSpeed + FastSpeedTolerance)
                        stateTime = 0f; // still coasting: the stagger counts from walking speed on
                    else if (stateTime >= staggerDuration)
                        ResumeWalking();
                    break;
            }
        }

        private void SetState(EnemyState state)
        {
            State = state;
            stateTime = 0f;
        }

        /// <summary>Flying bodies pass slow walls; walking, standing and resting ones are blocked by them.</summary>
        private void SetFlyingContacts(bool flying)
        {
            int contacts = flying ? flyingContacts : walkingContacts;
            circle.includeLayers = contacts;
            circle.excludeLayers = ~contacts;
            if (groupCollider != null)
            {
                groupCollider.Collider.includeLayers = contacts;
                groupCollider.Collider.excludeLayers = ~contacts;
            }
        }

        // ---------- walking ----------

        private void StepWander(float dt)
        {
            wanderTimer -= dt;
            if (wanderTimer <= 0f || Vector2.Distance(wanderPoint, Position) < settings.wanderReachedDistance)
                PickWanderPoint();

            Vector2 velocity = (wanderPoint - Position).normalized * settings.wanderSpeed;
            if (player != null)
                AvoidPlayer((Vector2)player.position - Position, ref velocity);
            // The engine damps the velocity during the step (v / (1 + dt x damping)): walk at the set speed.
            body.linearVelocity = velocity * (1f + dt * body.linearDamping);
        }

        /// <summary>After a stagger: a drifting enemy walks on in the direction it drifts (no velocity jump).</summary>
        private void ResumeWalking()
        {
            SetState(EnemyState.Wander);
            Vector2 velocity = body.linearVelocity;
            if (velocity.sqrMagnitude < 0.01f)
            {
                wanderTimer = WanderDelayAfterStagger;
                return;
            }
            PickWanderPoint();
            float distance = Random.Range(settings.wanderDistance.x, settings.wanderDistance.y);
            wanderPoint = ClampToArena(Position + velocity.normalized * distance);
        }

        private void PickWanderPoint()
        {
            float angle = Random.Range(0f, 2f * Mathf.PI);
            float distance = Random.Range(settings.wanderDistance.x, settings.wanderDistance.y);
            wanderPoint = ClampToArena(Position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance);
            wanderTimer = Random.Range(settings.wanderInterval.x, settings.wanderInterval.y);
        }

        private Vector2 ClampToArena(Vector2 point)
        {
            if (arena is Rect area)
            {
                float margin = Radius + settings.arenaMargin;
                point.x = Mathf.Clamp(point.x, area.xMin + margin, area.xMax - margin);
                point.y = Mathf.Clamp(point.y, area.yMin + margin, area.yMax - margin);
            }
            return point;
        }

        private void AvoidPlayer(Vector2 toPlayer, ref Vector2 velocity)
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

        // ---------- launched ----------

        private void Launch(Vector2 visibleVelocity, int chainDepth)
        {
            SetState(EnemyState.Launched);
            SetFlyingContacts(true);
            body.linearVelocity = visibleVelocity;
            ChainDepth = chainDepth;
            enemiesHit = 0;
            wallDamageReadyTime = 0f;
        }

        /// <summary>Leaves the flying state, keeping its velocity (the damping finishes it).</summary>
        private void EndLaunch()
        {
            if (health.IsDead)
            {
                Remove();
                return;
            }
            SetState(EnemyState.Stagger);
            SetFlyingContacts(false);
            staggerDuration = settings.postLaunchStagger;
        }

        /// <summary>No steering for a while (it only drifts), unless flying. Never shortens a stagger already running.</summary>
        private void Stagger(float duration)
        {
            if (State == EnemyState.Launched || InRigidGroup)
                return;
            float remaining = State == EnemyState.Stagger ? staggerDuration - stateTime : 0f;
            SetState(EnemyState.Stagger);
            SetFlyingContacts(false);
            staggerDuration = Mathf.Max(duration, remaining);
        }

        // ---------- contacts (after the engine resolved them) ----------

        private void OnCollisionEnter2D(Collision2D collision) => OnContact(collision);

        private void OnCollisionStay2D(Collision2D collision) => OnContact(collision);

        /// <summary>The enemy a collider belongs to (its own collider or its collider on a group body).</summary>
        private static BodySlingEnemy EnemyOf(Collider2D collider) =>
            collider.TryGetComponent(out BodySlingEnemy enemy) ? enemy
            : collider.TryGetComponent(out BodySlingGroupCollider member) ? member.Member
            : null;

        /// <summary>A contact of this enemy's collider (own, or on its group's body), after the engine resolved it.</summary>
        internal void OnContact(Collision2D collision)
        {
            if (State == EnemyState.Dead)
                return;
            BodySlingEnemy other = EnemyOf(collision.collider);
            if (other != null)
            {
                // Both enemies get the callback; the pair is handled once.
                if (serial < other.serial && other.State != EnemyState.Dead)
                    OnEnemyContact(other);
            }
            else if (collision.collider.gameObject.layer == obstacleLayer)
                OnWallContact(collision);
        }

        private void OnEnemyContact(BodySlingEnemy other)
        {
            if (group != null && group == other.group)
                return;
            if (TryStick(this, other))
                return;

            bool flying = State == EnemyState.Launched;
            bool otherFlying = other.State == EnemyState.Launched;
            if ((!flying && !otherFlying) || !IsPairReady(other))
                return;

            Vector2 normal = (Position - other.Position).normalized; // from the other to this
            float closingSpeed = -Vector2.Dot(lastVelocity - other.lastVelocity, normal);
            ImpactTier tier = settings.TierOf(closingSpeed / settings.visibleSpeedFactor);
            if (tier == ImpactTier.None)
                return;

            bool thisStrikes = flying && (!otherFlying || lastVelocity.sqrMagnitude >= other.lastVelocity.sqrMagnitude);
            if (thisStrikes)
                Strike(other, tier);
            else
                other.Strike(this, tier);
        }

        private bool IsPairReady(BodySlingEnemy other) =>
            !pairReadyTimes.TryGetValue(other, out float readyTime) || Time.fixedTime >= readyTime;

        /// <summary>This launched enemy hit <paramref name="struck"/>; the engine already exchanged the momentum.</summary>
        private void Strike(BodySlingEnemy struck, ImpactTier tier)
        {
            pairReadyTimes[struck] = struck.pairReadyTimes[this] = Time.fixedTime + settings.pairCooldown;
            BodySlingEvents.RaiseBounced();

            struck.AfterStruck(tier, ChainDepth + 1);

            float multiHit = 1f + Mathf.Min(settings.maxMultiHitBonus, enemiesHit * settings.multiHitBonus);
            float damage = settings.impactDamage.For(tier);
            struck.TakeDamage(damage * multiHit, true);
            enemiesHit++;
            TakeDamage(damage * settings.selfDamageRatio, false);
        }

        /// <summary>Flies on with the speed the engine gave it, or staggers if that is below the stop speed.</summary>
        private void AfterStruck(ImpactTier tier, int depth)
        {
            if (InRigidGroup)
            {
                group.Struck(depth); // the group's own step decides whether it flies
                return;
            }
            if (State == EnemyState.Launched)
            {
                ChainDepth = Mathf.Max(ChainDepth, depth);
                stateTime = 0f;
                return;
            }
            if (body.linearVelocity.magnitude >= VisibleStopSpeed)
            {
                int hits = enemiesHit;
                Launch(body.linearVelocity, depth);
                enemiesHit = hits;
            }
            else
                Stagger(settings.impactStagger.For(tier));
        }

        private void OnWallContact(Collision2D collision)
        {
            if (InRigidGroup)
            {
                group.MemberTouchedWall(this, collision);
                return;
            }
            if (State != EnemyState.Launched)
                return;
            WallTouched?.Invoke(this, collision.collider);
            if (State != EnemyState.Launched || !TryGetWallNormal(collision, out Vector2 normal))
                return;

            float speedIntoWall = -Vector2.Dot(lastVelocity, normal);
            if (speedIntoWall <= 0f)
                return;
            if (TierOfWallHit(speedIntoWall, ref wallDamageReadyTime, out float damage))
                TakeDamage(damage, false);
            BounceOffWall(normal, speedIntoWall);
        }

        /// <summary>Raises Bounced for a wall hit of at least the bump tier; true with the damage if it is due.</summary>
        private bool TierOfWallHit(float speedIntoWall, ref float readyTime, out float damage)
        {
            damage = 0f;
            ImpactTier tier = settings.TierOf(speedIntoWall / settings.visibleSpeedFactor);
            if (tier == ImpactTier.None)
                return false;
            BodySlingEvents.RaiseBounced();
            if (Time.fixedTime < readyTime)
                return false;
            readyTime = Time.fixedTime + settings.wallDamageCooldown;
            damage = settings.wallDamage.For(tier);
            return true;
        }

        /// <summary>Sets the speed away from the wall to wallBounce x the speed into it (the engine's own bounce depends on both materials).</summary>
        private Vector2 WallBounceChange(Vector2 normal, float speedIntoWall) =>
            normal * (settings.wallBounce * speedIntoWall - Vector2.Dot(Velocity, normal));

        private void BounceOffWall(Vector2 normal, float speedIntoWall) =>
            body.linearVelocity += WallBounceChange(normal, speedIntoWall);

        /// <summary>Contact normal pointing from the wall to this enemy.</summary>
        private bool TryGetWallNormal(Collision2D collision, out Vector2 normal)
        {
            normal = Vector2.zero;
            if (collision.contactCount == 0)
                return false;
            ContactPoint2D contact = collision.GetContact(0);
            normal = contact.normal;
            if (Vector2.Dot(normal, Position - contact.point) < 0f)
                normal = -normal;
            return true;
        }

        // ---------- damage ----------

        /// <summary>Killed while flying it keeps flying as a corpse until it stops, otherwise it is removed at once.</summary>
        private void TakeDamage(float amount, bool scores)
        {
            if (health.IsDead || amount <= 0f)
                return;

            health.TakeDamage(amount);
            if (scores)
                ScoreEvents.Gain(health.IsDead ? settings.killScore : settings.hitScore, Position);
            if (health.IsDead)
            {
                spriteRenderer.color = deadColor;
                if (State != EnemyState.Launched)
                    Remove();
            }
        }

        /// <summary>Leaves play at once (out of the simulation now, destroyed at the end of the frame).</summary>
        private void Remove()
        {
            SetState(EnemyState.Dead);
            active.Remove(this);
            LeaveGroup();
            body.simulated = false;
            Destroy(gameObject);
        }

        private void OnDamaged(float amount) => healthBar.SetActive(true);
    }
}
