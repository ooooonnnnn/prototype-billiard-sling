using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Makes a slung body damaging. Lives on the grabbed body's Rigidbody2D GameObject (the
    /// <see cref="Tether"/> adds it on first grab if it is missing and configures it on every grab).
    ///
    /// The body is "armed" while it is held by the tether, and after a throw that was faster than the
    /// threshold until its speed first drops to or below the threshold (that also ends the throw
    /// effect: damage multiplier back to 1). While armed and faster than the threshold, hitting
    /// another <see cref="IDamageable"/> deals
    /// damageFactor * DamageMultiplier * mass * impact speed (relative velocity), once per contact.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class SlingDamage : MonoBehaviour
    {
        private Rigidbody2D body;
        private float speedBeforeStep;

        public float SpeedThreshold { get; private set; }
        public float DamageFactor { get; private set; }

        /// <summary>Multiplies dealt damage. 1 normally; throw effects change it until the throw ends.</summary>
        public float DamageMultiplier { get; set; } = 1f;

        public bool IsHeld { get; private set; }

        /// <summary>True after a fast throw, until the body slows to the threshold.</summary>
        public bool IsThrown { get; private set; }

        public bool IsArmed => IsHeld || IsThrown;

        /// <summary>Armed and currently faster than the threshold.</summary>
        public bool IsDamaging => IsArmed && Body.linearVelocity.magnitude > SpeedThreshold;

        public Rigidbody2D Body => body != null ? body : body = GetComponent<Rigidbody2D>();

        public void Configure(float speedThreshold, float damageFactor)
        {
            SpeedThreshold = speedThreshold;
            DamageFactor = damageFactor;
        }

        /// <summary>Called by the tether when it attaches.</summary>
        public void BeginHold()
        {
            IsHeld = true;
            IsThrown = false;
            DamageMultiplier = 1f;
            speedBeforeStep = Body.linearVelocity.magnitude;
        }

        /// <summary>
        /// Called by the tether when it lets go. Returns true (and stays armed as thrown) when the body
        /// is faster than the threshold, i.e. the caller should apply the throw effect.
        /// </summary>
        public bool EndHold()
        {
            IsHeld = false;
            IsThrown = Body.linearVelocity.magnitude > SpeedThreshold;
            if (!IsThrown)
                DamageMultiplier = 1f;
            return IsThrown;
        }

        private void FixedUpdate()
        {
            // Speed going into this physics step, i.e. the speed a collision reported after the step hit with.
            speedBeforeStep = Body.linearVelocity.magnitude;

            if (IsThrown && speedBeforeStep <= SpeedThreshold)
            {
                IsThrown = false;
                DamageMultiplier = 1f;
            }
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (!IsArmed || speedBeforeStep <= SpeedThreshold)
                return;

            var target = collision.collider.GetComponentInParent<IDamageable>();
            if (target == null)
                return;

            float damage = DamageFactor * DamageMultiplier * Body.mass * collision.relativeVelocity.magnitude;
            target.TakeDamage(damage);
        }
    }
}
