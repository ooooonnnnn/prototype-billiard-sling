using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Created at runtime by a rigid glue group (see BodySlingEnemy.Glue.cs): the collider of one
    /// member on the group's compound Rigidbody2D. Forwards contacts and body hits to that member.
    /// </summary>
    [AddComponentMenu("")]
    public class BodySlingGroupCollider : MonoBehaviour, IBodySlingTarget
    {
        public BodySlingEnemy Member { get; internal set; }
        public CircleCollider2D Collider { get; internal set; }

        public Vector2 Position => Member.Position;
        public float Radius => Member.Radius;
        public bool CanBeHit => Member != null && Member.CanBeHit;

        public void HitByBody(Vector2 direction, float launchSpeed, float damage) =>
            Member.HitByBody(direction, launchSpeed, damage);

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (Member != null)
                Member.OnContact(collision);
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            if (Member != null)
                Member.OnContact(collision);
        }
    }
}
