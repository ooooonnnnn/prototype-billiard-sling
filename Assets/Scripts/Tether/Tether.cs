using System.Collections.Generic;
using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// The tether / sling. <see cref="Press"/> shoots a tip from the player toward an aim point; it
    /// travels in a straight line at <see cref="TipSpeed"/> and is cast against colliders every physics
    /// step (no tunneling). It reels back to the player when the button is released, when it has
    /// travelled <see cref="MaxDistance"/>, or when it hits anything that is not a grabbable
    /// <see cref="IGrabbable"/>. Hitting a grabbable attaches it with a max-distance-only
    /// DistanceJoint2D whose length is always <see cref="RopeLength"/>, wherever the grab happened:
    /// a slack rope that only goes taut at that length, so moving the player swings it (a body grabbed
    /// farther than that is pulled in to it).
    /// <see cref="Release"/> while attached throws it: the joint goes, the body keeps its velocity and,
    /// if it is at or above <see cref="FastSpeedThreshold"/>, gets its subtype's
    /// <see cref="IThrowEffect"/> (looked up through <see cref="IThrowEffectSource"/>).
    ///
    /// Instant grab: <see cref="Press(Vector2, IGrabbable)"/> with a grabbable target whose centre is
    /// within <see cref="MaxDistance"/> of the player attaches it at once (no hit detection, so
    /// nothing in between blocks it). Only the visual tip then travels from the player to the body
    /// at <see cref="TipSpeed"/>, following it; the line goes player -> tip until it arrives.
    ///
    /// While attached, the body's <see cref="TetheredCollisionImmunity"/> (added on the first grab if
    /// missing) keeps contacts with other rigidbodies from changing its velocity; it is turned off again
    /// on release.
    ///
    /// Grab kick: when the tether attaches to an enemy (a body with an <see cref="Enemy"/>; instant grab
    /// or tip hit, once per grab), the enemy gets an impulse of <see cref="GrabKickSettings.kickImpulse"/>
    /// along whichever of the two rope tangents (perpendicular to player -> enemy centre) is closest to
    /// the player's velocity; none if the player is slower than <see cref="GrabKickSettings.minPlayerSpeed"/>
    /// or no settings are assigned.
    ///
    /// Input is injected: <see cref="TetherMouseInput"/> calls Press/Release from the left mouse button,
    /// tests call them directly.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(LineRenderer))]
    public class Tether : MonoBehaviour
    {
        public enum TetherState { Idle, Extending, Retracting, Attached }

        [Tooltip("Speed of the tip while shooting out, units/s.")]
        [SerializeField, Min(0.01f)] private float tipSpeed = 25f;

        [Tooltip("Grab reach, units: how far the tip travels before reeling back without a grab.")]
        [SerializeField, Min(0.01f)] private float maxDistance = 5f;

        [Tooltip("Rope length while grabbing, units: the joint's max distance, whatever the grab distance (a body grabbed farther is pulled in to it).")]
        [SerializeField, Min(0.01f)] private float ropeLength = 5f;

        [Tooltip("Speed of the tip while reeling back to the player, units/s.")]
        [SerializeField, Min(0.01f)] private float reelSpeed = 30f;

        [Tooltip("A grabbed/thrown body at or above this speed (units/s) is damaging; a throw at or above it gets the throw effect.")]
        [SerializeField, Min(0f)] private float fastSpeedThreshold = 3.5f;

        [Tooltip("Global conversion factor: damage = mass * impact speed * this * the body's SlingDamage damageMultiplier (times the throw effect multiplier).")]
        [SerializeField, Min(0f)] private float damageFactor = 1f;

        [Tooltip("Layers the tip can hit. Anything hit that is not a grabbable IGrabbable makes it reel back.")]
        [SerializeField] private LayerMask tipHitMask = ~0;

        [Tooltip("Grab kick settings (impulse given to an enemy when first grabbed). None = no kick.")]
        [SerializeField] private GrabKickSettings grabKickSettings;

        [Tooltip("Line color.")]
        [SerializeField] private Color lineColor = Color.white;

        [Tooltip("Line color while the grabbed body is at or above the fast-speed threshold (it is damaging).")]
        [SerializeField] private Color fastLineColor = new Color(1f, 0.3f, 0.2f);

        private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();
        private Rigidbody2D playerBody;
        private LineRenderer line;

        private Vector2 launchOrigin;
        private Vector2 direction;
        private float travelled;
        private Vector2 tip;

        private IGrabbable grabbed;
        private Rigidbody2D grabbedBody;
        private SlingDamage grabbedSling;
        private TetheredCollisionImmunity grabbedImmunity;
        private DistanceJoint2D joint;
        private bool visualTipTravelling;

        public TetherState State { get; private set; } = TetherState.Idle;
        public Vector2 TipPosition => tip;
        public float TipSpeed => tipSpeed;
        public float MaxDistance => maxDistance;
        public float RopeLength => ropeLength;
        public float ReelSpeed => reelSpeed;
        public float FastSpeedThreshold => fastSpeedThreshold;
        public float DamageFactor => damageFactor;
        public IGrabbable Grabbed => grabbed;
        public GrabKickSettings GrabKickSettings { get => grabKickSettings; set => grabKickSettings = value; }
        public DistanceJoint2D Joint => joint;
        /// <summary>Attached by an instant grab and the visual tip has not reached the body yet.</summary>
        public bool VisualTipTravelling => visualTipTravelling;

        /// <summary>Button down with no target: shoot the tip toward <paramref name="aimWorld"/> (ignored unless idle).</summary>
        public void Press(Vector2 aimWorld) => Press(aimWorld, null);

        /// <summary>
        /// Button down: if <paramref name="target"/> is grabbable and its centre is within
        /// <see cref="MaxDistance"/>, grab it at once (only the visual tip travels); otherwise shoot the
        /// tip toward <paramref name="aimWorld"/> as usual. Ignored unless idle.
        /// </summary>
        public void Press(Vector2 aimWorld, IGrabbable target)
        {
            if (State != TetherState.Idle)
                return;

            if (target != null && target.CanBeGrabbed && target.Body != null
                && Vector2.Distance(playerBody.position, target.Body.position) <= maxDistance)
            {
                tip = playerBody.position;
                Attach(target);
                visualTipTravelling = true;
                return;
            }

            Vector2 toAim = aimWorld - playerBody.position;
            if (toAim.sqrMagnitude < 1e-8f)
                return;

            launchOrigin = playerBody.position;
            direction = toAim.normalized;
            travelled = 0f;
            tip = launchOrigin;
            State = TetherState.Extending;
        }

        /// <summary>Button up: reel back while extending, throw while attached.</summary>
        public void Release()
        {
            if (State == TetherState.Extending)
                State = TetherState.Retracting;
            else if (State == TetherState.Attached)
                Throw();
        }

        private void Awake()
        {
            playerBody = GetComponent<Rigidbody2D>();
            line = GetComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.enabled = false;
        }

        private void OnDisable()
        {
            if (State == TetherState.Attached)
                Throw();
            State = TetherState.Idle;
            if (line != null)
                line.enabled = false;
        }

        private void FixedUpdate()
        {
            switch (State)
            {
                case TetherState.Extending:
                    StepExtending();
                    break;
                case TetherState.Retracting:
                    StepRetracting();
                    break;
                case TetherState.Attached:
                    if (grabbedBody == null)
                        Detach();
                    else if (visualTipTravelling)
                        StepVisualTip();
                    break;
            }
        }

        private void StepExtending()
        {
            float step = Mathf.Min(tipSpeed * Time.fixedDeltaTime, maxDistance - travelled);
            Vector2 from = tip;

            if (TryCast(from, step, out RaycastHit2D hit))
            {
                tip = hit.point;
                travelled += hit.distance;
                var grabbable = hit.collider.GetComponentInParent<IGrabbable>();
                if (grabbable != null && grabbable.CanBeGrabbed && grabbable.Body != null)
                    Attach(grabbable);
                else
                    State = TetherState.Retracting;
                return;
            }

            travelled += step;
            tip = launchOrigin + direction * travelled;
            if (travelled >= maxDistance - 1e-5f)
                State = TetherState.Retracting;
        }

        /// <summary>Nearest non-player collider along the tip's path this step.</summary>
        private bool TryCast(Vector2 from, float distance, out RaycastHit2D nearest)
        {
            nearest = default;
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(tipHitMask);

            int count = Physics2D.Raycast(from, direction, filter, hits, distance);
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D h = hits[i];
                if (h.collider.attachedRigidbody == playerBody)
                    continue;
                if (!found || h.distance < nearest.distance)
                {
                    nearest = h;
                    found = true;
                }
            }
            return found;
        }

        /// <summary>Instant grab: the visual tip moves toward the grabbed body's current centre (no hit detection).</summary>
        private void StepVisualTip()
        {
            Vector2 target = grabbedBody.position;
            tip = Vector2.MoveTowards(tip, target, tipSpeed * Time.fixedDeltaTime);
            if ((tip - target).sqrMagnitude < 1e-6f)
                visualTipTravelling = false;
        }

        private void StepRetracting()
        {
            Vector2 player = playerBody.position;
            tip = Vector2.MoveTowards(tip, player, reelSpeed * Time.fixedDeltaTime);
            if ((tip - player).sqrMagnitude < 1e-6f)
                State = TetherState.Idle;
        }

        private void Attach(IGrabbable grabbable)
        {
            grabbed = grabbable;
            grabbedBody = grabbable.Body;

            grabbedSling = grabbedBody.GetComponent<SlingDamage>();
            if (grabbedSling == null)
                grabbedSling = grabbedBody.gameObject.AddComponent<SlingDamage>();
            grabbedSling.Configure(fastSpeedThreshold, damageFactor);

            grabbedImmunity = grabbedBody.GetComponent<TetheredCollisionImmunity>();
            if (grabbedImmunity == null)
                grabbedImmunity = grabbedBody.gameObject.AddComponent<TetheredCollisionImmunity>();
            grabbedImmunity.enabled = true;

            joint = gameObject.AddComponent<DistanceJoint2D>();
            joint.connectedBody = grabbedBody;
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = Vector2.zero;
            joint.connectedAnchor = Vector2.zero;
            joint.autoConfigureDistance = false;
            joint.distance = ropeLength;
            joint.maxDistanceOnly = true;
            joint.enableCollision = true;
            grabbedImmunity.Rope = joint;

            State = TetherState.Attached;
            grabbedSling.BeginHold();
            grabbed.OnGrabbed();
            ApplyGrabKick();
        }

        /// <summary>
        /// Grab kick (enemies only): impulse along the rope tangent closest to the player's velocity.
        /// On a tie (velocity along the rope) the counter-clockwise tangent is used.
        /// </summary>
        private void ApplyGrabKick()
        {
            if (grabKickSettings == null || grabbedBody.GetComponent<Enemy>() == null)
                return;
            Vector2 velocity = playerBody.linearVelocity;
            if (velocity.magnitude < grabKickSettings.minPlayerSpeed || velocity.sqrMagnitude < 1e-12f)
                return;
            Vector2 rope = grabbedBody.position - playerBody.position;
            if (rope.sqrMagnitude < 1e-12f)
                return;
            Vector2 tangent = new Vector2(-rope.y, rope.x).normalized;
            if (Vector2.Dot(tangent, velocity) < 0f)
                tangent = -tangent;
            grabbedBody.AddForce(tangent * grabKickSettings.kickImpulse, ForceMode2D.Impulse);
        }

        private void Throw()
        {
            IGrabbable thrown = grabbed;
            Rigidbody2D body = grabbedBody;
            SlingDamage sling = grabbedSling;
            Detach();
            if (body == null)
                return;

            thrown.OnReleased();
            if (sling.EndHold())
            {
                var source = (thrown as Component)?.GetComponent<IThrowEffectSource>();
                source?.ThrowEffect?.Apply(body, sling);
            }
        }

        /// <summary>Removes the joint and forgets the grabbed body (no callbacks).</summary>
        private void Detach()
        {
            if (joint != null)
            {
                joint.enabled = false;
                Destroy(joint);
            }
            joint = null;
            if (grabbedImmunity != null)
            {
                grabbedImmunity.enabled = false;
                grabbedImmunity.Rope = null;
            }
            grabbedImmunity = null;
            grabbed = null;
            grabbedBody = null;
            grabbedSling = null;
            visualTipTravelling = false;
            State = TetherState.Idle;
        }

        private void LateUpdate()
        {
            if (State == TetherState.Idle)
            {
                line.enabled = false;
                return;
            }

            Vector3 start = transform.position;
            Vector3 end;
            Color color = lineColor;
            if (State == TetherState.Attached && grabbedBody != null)
            {
                end = visualTipTravelling ? new Vector3(tip.x, tip.y, start.z) : grabbedBody.transform.position;
                if (grabbedBody.linearVelocity.magnitude >= fastSpeedThreshold)
                    color = fastLineColor;
            }
            else
            {
                end = new Vector3(tip.x, tip.y, start.z);
            }

            line.enabled = true;
            line.startColor = color;
            line.endColor = color;
            line.SetPosition(0, start);
            line.SetPosition(1, end);
        }
    }
}
