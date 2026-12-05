using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Makes a slung body damaging. Lives on the grabbed body's Rigidbody2D GameObject (the
    /// <see cref="Tether"/> adds it on first grab if it is missing and configures it on every grab).
    ///
    /// The body is "armed" while it is held by the tether, and after a throw at or above the
    /// threshold until its speed first drops below the threshold (that also ends the throw effect:
    /// effect multiplier back to 1). While armed and at or above the threshold, hitting another
    /// <see cref="IDamageable"/> deals, once per contact:
    ///   damage = momentum * conversion factor * factor (* throw effect multiplier)
    ///          = mass * impact speed * DamageFactor * DamageMultiplier * EffectMultiplier
    /// and 0 below the threshold. The slung body itself takes the same damage on that contact, if it
    /// has an <see cref="IDamageable"/> of its own (e.g. an enemy's Health; inanimate grabbables have none).
    /// A damaging hit on a living <see cref="Enemy"/> raises one <see cref="ScoreEvents.Gain"/> of
    /// its HitScore, plus its KillScore if that hit killed it. Self-damage never scores.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class SlingDamage : MonoBehaviour
    {
        [Tooltip("Per-object damage factor: damage = mass * impact speed * tether damageFactor * this (* throw effect multiplier). 0 = deals no damage.")]
        [SerializeField, Min(0f)] private float damageMultiplier = 1f;

        private Rigidbody2D body;
        private float speedBeforeStep;

        public float SpeedThreshold { get; private set; }

        /// <summary>Conversion factor from momentum to damage, set by the tether on grab (its damageFactor).</summary>
        public float DamageFactor { get; private set; }

        /// <summary>The serialized per-object factor (Inspector "Damage Multiplier").</summary>
        public float DamageMultiplier
        {
            get => damageMultiplier;
            set => damageMultiplier = Mathf.Max(0f, value);
        }

        /// <summary>Runtime throw-effect multiplier. 1 normally; throw effects change it until the throw ends.</summary>
        public float EffectMultiplier { get; set; } = 1f;

        public bool IsHeld { get; private set; }

        /// <summary>True after a throw at or above the threshold, until the body slows below it.</summary>
        public bool IsThrown { get; private set; }

        public bool IsArmed => IsHeld || IsThrown;

        /// <summary>Armed and currently at or above the threshold.</summary>
        public bool IsDamaging => IsArmed && IsFast(Body.linearVelocity.magnitude);

        public Rigidbody2D Body => body != null ? body : body = GetComponent<Rigidbody2D>();

        /// <summary>The damaging condition: speed >= threshold.</summary>
        public bool IsFast(float speed) => speed >= SpeedThreshold;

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
            EffectMultiplier = 1f;
            speedBeforeStep = Body.linearVelocity.magnitude;
        }

        /// <summary>
        /// Called by the tether when it lets go. Returns true (and stays armed as thrown) when the body
        /// is at or above the threshold, i.e. the caller should apply the throw effect.
        /// </summary>
        public bool EndHold()
        {
            IsHeld = false;
            IsThrown = IsFast(Body.linearVelocity.magnitude);
            if (!IsThrown)
                EffectMultiplier = 1f;
            return IsThrown;
        }

        private void FixedUpdate()
        {
            // Speed going into this physics step, i.e. the speed a collision reported after the step hit with.
            speedBeforeStep = Body.linearVelocity.magnitude;

            if (IsThrown && !IsFast(speedBeforeStep))
            {
                IsThrown = false;
                EffectMultiplier = 1f;
            }
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (!IsArmed || !IsFast(speedBeforeStep))
                return;

            var target = collision.collider.GetComponentInParent<IDamageable>();
            if (target == null)
                return;

            float momentum = Body.mass * collision.relativeVelocity.magnitude;
            float damage = momentum * DamageFactor * DamageMultiplier * EffectMultiplier;
            // Score only for a hit that actually damages a living enemy (its Health is the target).
            var enemy = collision.collider.GetComponentInParent<Enemy>();
            bool scores = damage > 0f && enemy != null && enemy.Health != null
                          && ReferenceEquals(target, enemy.Health) && !enemy.Health.IsDead;

            target.TakeDamage(damage);
            if (damage <= 0f)
                return;

            if (scores)
            {
                int amount = enemy.HitScore + (enemy.Health.IsDead ? enemy.KillScore : 0);
                ScoreEvents.Gain(amount, enemy.transform.position);
            }

            // The slung body takes the same damage (once per contact, like the target).
            var self = GetComponentInParent<IDamageable>();
            if (self != null && !ReferenceEquals(self, target))
                self.TakeDamage(damage);
        }
    }
}
