using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// While enabled (the <see cref="Tether"/> enables it on attach, with <see cref="Rope"/> set to its
    /// joint, and disables it on release), contacts with other non-static Rigidbody2Ds do not change this
    /// body's velocity: it moves on as if the collision had not happened. The other body keeps its full
    /// collision response, and every collision callback (e.g. <see cref="SlingDamage"/>) still fires.
    /// Colliders without a Rigidbody2D (or with a Static one) still act normally, so the body still
    /// bounces off walls and obstacles.
    ///
    /// How: the velocity going into each physics step is recorded in FixedUpdate. After a step in which
    /// the body touched another rigidbody, the collision callbacks replace its velocity with the one it
    /// would have had without those contacts: the recorded velocity, plus gravity and linear damping,
    /// plus the impulses of this step's static contacts, then limited by the rope (a taut rope removes
    /// the outward speed relative to the player). Rebuilding from the pre-step velocity (instead of
    /// subtracting the reported contact impulses) also drops the extra rope impulse a contact provokes
    /// and any continuous-collision impulse that is not reported.
    /// </summary>
    [DefaultExecutionOrder(-100)] // before SlingDamage etc. read the velocity in FixedUpdate
    [RequireComponent(typeof(Rigidbody2D))]
    public class TetheredCollisionImmunity : MonoBehaviour
    {
        private const float TautSlop = 0.01f;

        private Rigidbody2D body;

        private Vector2 velocityBeforeStep;
        private float angularVelocityBeforeStep;
        private Vector2 staticImpulse;
        private float staticAngularImpulse;
        private bool touchedRigidbody;

        public Rigidbody2D Body => body != null ? body : body = GetComponent<Rigidbody2D>();

        /// <summary>The tether's rope (max-distance joint on the player, connected to this body), or null.</summary>
        public DistanceJoint2D Rope { get; set; }

        private void OnEnable() => BeginStep();

        private void FixedUpdate() => BeginStep();

        private void BeginStep()
        {
            velocityBeforeStep = Body.linearVelocity;
            angularVelocityBeforeStep = Body.angularVelocity;
            staticImpulse = Vector2.zero;
            staticAngularImpulse = 0f;
            touchedRigidbody = false;
        }

        // Collision messages also reach disabled behaviours, hence the explicit enabled checks.
        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (enabled)
                HandleContact(collision);
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            if (enabled)
                HandleContact(collision);
        }

        private void HandleContact(Collision2D collision)
        {
            if (Body.bodyType != RigidbodyType2D.Dynamic || Body.mass <= 0f)
                return;

            Rigidbody2D other = collision.rigidbody;
            if (other != null && other != Body && other.bodyType != RigidbodyType2D.Static)
            {
                touchedRigidbody = true;
            }
            else
            {
                // Static contact: keep what it did to this body (per contact: normal impulse along the
                // contact normal, which points toward this body, plus friction along the tangent).
                Vector2 centre = Body.worldCenterOfMass;
                int count = collision.contactCount;
                for (int i = 0; i < count; i++)
                {
                    ContactPoint2D contact = collision.GetContact(i);
                    Vector2 n = contact.normal;
                    Vector2 impulse = n * contact.normalImpulse + new Vector2(n.y, -n.x) * contact.tangentImpulse;
                    staticImpulse += impulse;
                    Vector2 r = contact.point - centre;
                    staticAngularImpulse += r.x * impulse.y - r.y * impulse.x;
                }
            }

            // Callbacks of one step can come in any order: recompute after each one, so the last wins.
            if (touchedRigidbody)
                ApplyVelocityWithoutRigidbodyContacts();
        }

        private void ApplyVelocityWithoutRigidbodyContacts()
        {
            float dt = Time.fixedDeltaTime;

            Vector2 velocity = velocityBeforeStep + Physics2D.gravity * (Body.gravityScale * dt);
            velocity *= 1f / (1f + dt * Body.linearDamping);
            velocity += staticImpulse / Body.mass;

            if (Rope != null && Rope.enabled && Rope.connectedBody == Body && Rope.attachedRigidbody != null)
            {
                Rigidbody2D anchor = Rope.attachedRigidbody;
                Vector2 offset = Body.position - anchor.position;
                float distance = offset.magnitude;
                if (distance > 1e-4f && distance >= Rope.distance - TautSlop)
                {
                    Vector2 outward = offset / distance;
                    float outwardSpeed = Vector2.Dot(velocity - anchor.linearVelocity, outward);
                    if (outwardSpeed > 0f)
                        velocity -= outward * outwardSpeed;
                }
            }

            Body.linearVelocity = velocity;

            if (!Body.freezeRotation && Body.inertia > 0f)
            {
                float angular = angularVelocityBeforeStep / (1f + dt * Body.angularDamping);
                angular += staticAngularImpulse / Body.inertia * Mathf.Rad2Deg;
                Body.angularVelocity = angular;
            }
        }
    }
}
