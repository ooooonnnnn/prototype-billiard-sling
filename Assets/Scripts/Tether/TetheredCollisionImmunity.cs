using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// While enabled (the <see cref="Tether"/> enables it on attach and disables it on release), contacts
    /// with other non-static Rigidbody2Ds do not change this body's velocity: after each physics step the
    /// impulses those contacts applied to this body are taken back out of its velocity, so it moves on as
    /// if the collision had not happened (the rope joint, static colliders and damping still act normally).
    /// The other body keeps its full collision response, and every collision callback (e.g.
    /// <see cref="SlingDamage"/>) still fires. Colliders without a Rigidbody2D (or with a Static one) are
    /// left alone, so the body still bounces off walls and obstacles.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class TetheredCollisionImmunity : MonoBehaviour
    {
        private Rigidbody2D body;

        public Rigidbody2D Body => body != null ? body : body = GetComponent<Rigidbody2D>();

        // Collision messages also reach disabled behaviours, hence the explicit enabled checks.
        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (enabled)
                UndoContactImpulses(collision);
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            if (enabled)
                UndoContactImpulses(collision);
        }

        /// <summary>
        /// Removes from this body's velocity what the contacts with <paramref name="collision"/>'s body
        /// added during the last step: per contact the impulse is normal * normalImpulse plus the friction
        /// impulse along the tangent (normal rotated -90 degrees), and the velocity change is impulse / mass.
        /// </summary>
        private void UndoContactImpulses(Collision2D collision)
        {
            Rigidbody2D other = collision.rigidbody;
            if (other == null || other == Body || other.bodyType == RigidbodyType2D.Static)
                return;
            if (Body.bodyType != RigidbodyType2D.Dynamic || Body.mass <= 0f)
                return;

            Vector2 linear = Vector2.zero;
            float angular = 0f;
            Vector2 centre = Body.worldCenterOfMass;
            int count = collision.contactCount;
            for (int i = 0; i < count; i++)
            {
                ContactPoint2D contact = collision.GetContact(i);
                Vector2 n = contact.normal; // points toward this body
                Vector2 impulse = n * contact.normalImpulse + new Vector2(n.y, -n.x) * contact.tangentImpulse;
                linear += impulse;
                Vector2 r = contact.point - centre;
                angular += r.x * impulse.y - r.y * impulse.x;
            }

            Body.linearVelocity -= linear / Body.mass;
            if (!Body.freezeRotation && Body.inertia > 0f)
                Body.angularVelocity -= angular / Body.inertia * Mathf.Rad2Deg;
        }
    }
}
