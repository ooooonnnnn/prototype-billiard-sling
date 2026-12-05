using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// On a target's hittable collider GameObject (static collider, no Rigidbody2D). When a projectile
    /// (a body with <see cref="SlingDamage"/>) hits it while damaging (armed and impact speed at or
    /// above its threshold), raises <see cref="ScoreEvents.Gain"/> once per contact with
    /// <see cref="ScoreValue"/> (+ the group's final-target bonus) at the contact point.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class HittableCollider : MonoBehaviour
    {
        [Tooltip("Score gained when a damaging projectile hits this collider.")]
        [SerializeField, Min(0)] private int scoreValue = 100;

        public int ScoreValue
        {
            get => scoreValue;
            set => scoreValue = Mathf.Max(0, value);
        }

        /// <summary>The target this collider belongs to (nearest <see cref="Target"/> above it), or null.</summary>
        public Target Target => GetComponentInParent<Target>();

        /// <summary>Score for one hit: <see cref="ScoreValue"/> plus the final-target bonus, if any.</summary>
        public int HitScore
        {
            get
            {
                Target target = Target;
                return target != null ? target.ScoreFor(scoreValue) : scoreValue;
            }
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            Rigidbody2D body = collision.rigidbody;
            if (body == null)
                return;

            var projectile = body.GetComponent<SlingDamage>();
            // Same damaging condition as SlingDamage: armed, and impact speed at or above the threshold.
            if (projectile == null || !projectile.IsArmed || !projectile.IsFast(collision.relativeVelocity.magnitude))
                return;

            Vector2 point = collision.contactCount > 0 ? collision.GetContact(0).point : (Vector2)transform.position;
            ScoreEvents.Gain(HitScore, point);
        }
    }
}
