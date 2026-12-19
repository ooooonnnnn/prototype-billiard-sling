using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BilliardSling
{
    /// <summary>
    /// The body-sling player: walks toward the cursor, is pulled back by dragging with LMB and launches
    /// itself the opposite way on release, passing through and hitting every <see cref="IBodySlingTarget"/>
    /// on its path. The motion is computed here, every rendered frame, on a kinematic Rigidbody2D: the body
    /// follows the cursor and launches in the same frame as the input, and the result doesn't depend on the
    /// frame rate. Walls are respected with circle casts, so nothing tunnels at any speed.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public class BodySlingPlayer : MonoBehaviour
    {
        // Simulation step of the HTML reference. The flight reproduces its per-step sum exactly.
        private const float ReferenceStep = 1f / 120f;

        // Gap kept between the cast circle and walls, so a cast never starts inside one.
        private const float Skin = 0.01f;
        private const int MaxSlides = 4;

        private enum State { Walking, Dragging, Flying }

        [Header("Walking")]
        [Tooltip("Top walking speed (units/s).")]
        [SerializeField, Min(0f)] private float walkSpeed = 8.571f;
        [Tooltip("Velocity change per axis (units/s^2).")]
        [SerializeField, Min(0f)] private float walkAcceleration = 100f;
        [Tooltip("No walking within this distance of the cursor.")]
        [SerializeField, Min(0f)] private float stopDistance = 0.4286f;
        [Tooltip("Beyond the stop distance, walking speed ramps up to full over this distance.")]
        [SerializeField, Min(0.001f)] private float slowDistance = 1.607f;

        [Header("Drag")]
        [Tooltip("Longest pull-back; full power.")]
        [SerializeField, Min(0.001f)] private float maxDrag = 2.4107f;
        [Tooltip("Releasing a shorter pull-back than this does nothing.")]
        [SerializeField, Min(0.001f)] private float minDrag = 0.3214f;

        [Header("Flight")]
        [Tooltip("Launch speed at zero power (units/s).")]
        [SerializeField, Min(0f)] private float minLaunchSpeed = 22.143f;
        [Tooltip("Launch speed at full power (units/s).")]
        [SerializeField, Min(0f)] private float maxLaunchSpeed = 56.25f;
        [Tooltip("Flight time at zero power (s).")]
        [SerializeField, Min(0.01f)] private float minFlightDuration = 0.39f;
        [Tooltip("Flight time at full power (s).")]
        [SerializeField, Min(0.01f)] private float maxFlightDuration = 0.45f;
        [Tooltip("Exponential slowdown: speed = launch speed * exp(-drag * time / duration).")]
        [SerializeField, Min(0.001f)] private float flightDrag = 4f;

        [Header("Enemy hits")]
        [Tooltip("Extra reach added to both radii when testing hits.")]
        [SerializeField, Min(0f)] private float hitMargin = 0.071f;
        [Tooltip("Speed given to a hit enemy at zero power (units/s).")]
        [SerializeField, Min(0f)] private float minEnemyLaunchSpeed = 19.286f;
        [Tooltip("Speed given to a hit enemy at full power (units/s).")]
        [SerializeField, Min(0f)] private float maxEnemyLaunchSpeed = 43.572f;
        [Tooltip("Damage at zero power (the result is rounded).")]
        [SerializeField, Min(0f)] private float minDamage = 7f;
        [Tooltip("Damage at full power (the result is rounded).")]
        [SerializeField, Min(0f)] private float maxDamage = 28f;

        [Header("World")]
        [Tooltip("What blocks the player. Nothing = the Obstacle and SlowWall layers.")]
        [SerializeField] private LayerMask wallMask;
        [Tooltip("What the flying player can hit. Nothing = the Enemy layer.")]
        [SerializeField] private LayerMask enemyMask;
        [Tooltip("Camera used to convert the cursor to a world point. Defaults to Camera.main.")]
        [SerializeField] private Camera worldCamera;

        private readonly List<RaycastHit2D> castHits = new List<RaycastHit2D>();
        private readonly HashSet<IBodySlingTarget> hitThisFlight = new HashSet<IBodySlingTarget>();

        private Rigidbody2D body;
        private CircleCollider2D circle;
        private ContactFilter2D wallFilter;
        private ContactFilter2D enemyFilter;
        private Vector2? cursorOverride;

        private State state;
        private Vector2 position;
        private Vector2 velocity;
        private Vector2 cursorOrigin;
        private float flightTime;
        private float flightDuration;
        private float launchSpeed;

        /// <summary>True from launch until the flight ends.</summary>
        public bool IsInFlight => state == State.Flying;

        /// <summary>True while the player is being pulled back.</summary>
        public bool IsDragging => state == State.Dragging;

        /// <summary>Where the current (or last) drag started.</summary>
        public Vector2 Anchor { get; private set; }

        /// <summary>Current position, updated every frame.</summary>
        public Vector2 Position => position;

        public float Radius => circle.radius;

        /// <summary>Actual pull-back as a fraction of the maximum (0..1); kept during the flight.</summary>
        public float Power { get; private set; }

        /// <summary>Launch direction: opposite to the pull-back; zero when not pulled back.</summary>
        public Vector2 LaunchDirection { get; private set; }

        /// <summary>
        /// Replaces the cursor and the mouse button (used by tests, with <see cref="Press"/> and
        /// <see cref="Release"/>). Pass null to use the mouse again.
        /// </summary>
        public void SetCursorOverride(Vector2? cursor) => cursorOverride = cursor;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            circle = GetComponent<CircleCollider2D>();
            wallFilter = EnemyLayers.Filter(EnemyLayers.OrDefault(wallMask, EnemyLayers.Obstacle, EnemyLayers.SlowWall));
            enemyFilter = EnemyLayers.Filter(EnemyLayers.OrDefault(enemyMask, EnemyLayers.Enemy));
            enemyFilter.useTriggers = true;
            if (worldCamera == null)
                worldCamera = Camera.main;
        }

        private void OnEnable()
        {
            position = transform.position;
            StartWalking();
        }

        private void OnDisable()
        {
            StartWalking();
            body.linearVelocity = Vector2.zero;
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
                return;

            bool hasCursor = TryGetCursor(out Vector2 cursor);
            Mouse mouse = cursorOverride.HasValue ? null : Mouse.current;

            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                Press();

            if (state == State.Dragging && hasCursor)
                Drag(cursor);

            if (mouse != null && state == State.Dragging && !mouse.leftButton.isPressed)
                Release();

            if (state == State.Flying)
                Fly(deltaTime);
            else if (state == State.Walking)
                Walk(hasCursor ? cursor : position, deltaTime);

            // The body has to carry the velocity for readers of Rigidbody2D.linearVelocity. Physics steps
            // therefore move it between frames, but this position always overwrites the result.
            transform.position = new Vector3(position.x, position.y, transform.position.z);
            body.position = position;
            body.linearVelocity = velocity;
        }

        /// <summary>Starts a drag at the cursor. Ignored unless walking.</summary>
        public void Press()
        {
            if (state != State.Walking || !TryGetCursor(out Vector2 cursor))
                return;

            state = State.Dragging;
            velocity = Vector2.zero;
            Anchor = position;
            cursorOrigin = cursor;
            Power = 0f;
            LaunchDirection = Vector2.zero;
        }

        /// <summary>Ends the drag: launches, or goes back to walking if barely pulled back.</summary>
        public void Release()
        {
            if (state != State.Dragging)
                return;

            if (Vector2.Distance(position, Anchor) < minDrag)
            {
                StartWalking();
                return;
            }

            state = State.Flying;
            flightTime = 0f;
            flightDuration = Mathf.Lerp(minFlightDuration, maxFlightDuration, Power);
            launchSpeed = Mathf.Lerp(minLaunchSpeed, maxLaunchSpeed, Power);
            velocity = LaunchDirection * launchSpeed;
            hitThisFlight.Clear();
            BodySlingEvents.RaiseFlightStarted();
        }

        private void StartWalking()
        {
            state = State.Walking;
            velocity = Vector2.zero;
        }

        private bool TryGetCursor(out Vector2 cursor)
        {
            if (cursorOverride.HasValue)
            {
                cursor = cursorOverride.Value;
                return true;
            }
            return MouseInput.TryGetWorldPosition(worldCamera, out cursor);
        }

        private void Walk(Vector2 cursor, float deltaTime)
        {
            int steps = Mathf.CeilToInt(deltaTime / ReferenceStep);
            float step = deltaTime / steps;
            for (int i = 0; i < steps; i++)
            {
                Vector2 toCursor = cursor - position;
                float distance = toCursor.magnitude;
                Vector2 target = Vector2.zero;
                if (distance > stopDistance)
                    target = toCursor / distance * (walkSpeed * Mathf.Min(1f, (distance - stopDistance) / slowDistance));

                velocity.x = Mathf.MoveTowards(velocity.x, target.x, walkAcceleration * step);
                velocity.y = Mathf.MoveTowards(velocity.y, target.y, walkAcceleration * step);
                Slide(velocity * step, ref velocity);
            }
        }

        private void Drag(Vector2 cursor)
        {
            Vector2 goal = Anchor + Vector2.ClampMagnitude(cursor - cursorOrigin, maxDrag);
            Vector2 unused = Vector2.zero;
            Slide(goal - position, ref unused);

            // The actual displacement sets the power, so a wall can't be charged through.
            Vector2 pull = position - Anchor;
            Power = Mathf.Clamp01(pull.magnitude / maxDrag);
            LaunchDirection = -pull.normalized;
        }

        private void Fly(float deltaTime)
        {
            float travelled = FlightDistance(flightTime);
            flightTime = Mathf.Min(flightTime + deltaTime, flightDuration);
            float move = FlightDistance(flightTime) - travelled;

            Vector2 from = position;
            bool hitWall = CastWalls(LaunchDirection, move, out RaycastHit2D wall);
            if (hitWall)
                MoveToWall(LaunchDirection, move, wall);
            else
                position += LaunchDirection * move;
            velocity = LaunchDirection * (launchSpeed * Mathf.Exp(-flightDrag * flightTime / flightDuration));

            HitTargets(from, position);

            if (state == State.Flying && (hitWall || flightTime >= flightDuration))
                StartWalking();
        }

        /// <summary>
        /// Distance flown after <paramref name="time"/>: the reference adds speed * step every 1/120 s;
        /// this is the closed form of that sum, continuous in time.
        /// </summary>
        private float FlightDistance(float time)
        {
            float decay = flightDrag / flightDuration;
            float ratio = Mathf.Exp(-decay * ReferenceStep);
            return launchSpeed * ReferenceStep * ratio * (1f - Mathf.Exp(-decay * time)) / (1f - ratio);
        }

        private void HitTargets(Vector2 from, Vector2 to)
        {
            Vector2 path = to - from;
            int count = Physics2D.CircleCast(from, Radius + hitMargin, path.normalized, enemyFilter, castHits, path.magnitude);
            for (int i = 0; i < count; i++)
            {
                var target = castHits[i].collider.GetComponentInParent<IBodySlingTarget>();
                if (target == null || !target.CanBeHit || hitThisFlight.Contains(target))
                    continue;

                // The collider may be larger than the body (e.g. a trigger): the target's own circle decides.
                float along = path.sqrMagnitude > 0f
                    ? Mathf.Clamp01(Vector2.Dot(target.Position - from, path) / path.sqrMagnitude)
                    : 0f;
                if (Vector2.Distance(target.Position, from + path * along) > Radius + target.Radius + hitMargin)
                    continue;

                hitThisFlight.Add(target);
                target.HitByBody(LaunchDirection,
                    Mathf.Lerp(minEnemyLaunchSpeed, maxEnemyLaunchSpeed, Power),
                    Mathf.Floor(Mathf.Lerp(minDamage, maxDamage, Power) + 0.5f));
            }
        }

        /// <summary>Moves by <paramref name="move"/>, sliding along walls; removes the blocked part of a velocity.</summary>
        private void Slide(Vector2 move, ref Vector2 slideVelocity)
        {
            Vector2 wanted = move;
            for (int i = 0; i < MaxSlides; i++)
            {
                float distance = move.magnitude;
                if (distance < 1e-5f)
                    return;

                Vector2 direction = move / distance;
                if (!CastWalls(direction, distance, out RaycastHit2D wall))
                {
                    position += move;
                    return;
                }

                float travelled = MoveToWall(direction, distance, wall);

                Vector2 normal = wall.normal;
                move = direction * (distance - travelled);
                move -= Mathf.Min(0f, Vector2.Dot(move, normal)) * normal;
                slideVelocity -= Mathf.Min(0f, Vector2.Dot(slideVelocity, normal)) * normal;
                if (Vector2.Dot(move, wanted) <= 0f)
                    return;
            }
        }

        /// <summary>
        /// Moves up to a wall found by <see cref="CastWalls"/>, keeping the gap along its normal (also when
        /// grazing it). Returns the distance travelled.
        /// </summary>
        private float MoveToWall(Vector2 direction, float distance, RaycastHit2D wall)
        {
            float travelled = Mathf.Min(distance, wall.distance);
            float gap = (wall.distance - travelled) * -Vector2.Dot(direction, wall.normal);
            position += direction * travelled + wall.normal * Mathf.Max(0f, Skin - gap);
            return travelled;
        }

        /// <summary>First wall within the move that the player is moving into.</summary>
        private bool CastWalls(Vector2 direction, float distance, out RaycastHit2D wall)
        {
            int count = Physics2D.CircleCast(position, Radius - Skin, direction, wallFilter, castHits, distance + Skin);
            for (int i = 0; i < count; i++)
            {
                if (Vector2.Dot(direction, castHits[i].normal) < -1e-4f)
                {
                    wall = castHits[i];
                    return true;
                }
            }
            wall = default;
            return false;
        }
    }
}
