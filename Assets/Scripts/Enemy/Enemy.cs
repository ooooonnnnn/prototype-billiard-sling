using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Base enemy: wires Health, KnockOut and EnemyMovement together and implements
    /// <see cref="IGrabbable"/>. Always grabbable (conscious or dead). The AI drives the body only
    /// while it is not knocked out (i.e. dead), not grabbed, and not moving faster than its walk
    /// speed (<see cref="EnemyMovement.MaxSpeed"/> + <see cref="FastSpeedTolerance"/>): a thrown,
    /// slung or knocked-flying enemy coasts freely and its AI resumes once it has slowed to walk
    /// speed. While grabbed the knock-out timer is paused. Destroys itself <see cref="DespawnDelay"/>
    /// seconds after death. Damage goes to the <see cref="BilliardSling.Health"/> component
    /// (the IDamageable).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Health), typeof(KnockOut))]
    [RequireComponent(typeof(EnemyMovement))]
    [DefaultExecutionOrder(-10)] // decide AI on/off before EnemyMovement.FixedUpdate steers
    public class Enemy : MonoBehaviour, IGrabbable
    {
        /// <summary>
        /// Units/s above <see cref="EnemyMovement.MaxSpeed"/> before the enemy counts as moving fast
        /// (AI paused). Fixed, so walking at max speed or small shoves don't toggle the AI.
        /// </summary>
        public const float FastSpeedTolerance = 0.25f;

        [Tooltip("Seconds between death and the enemy being removed.")]
        [SerializeField, Min(0f)] private float despawnDelay = 3f;

        [Tooltip("Score for a damaging sling hit on this enemy.")]
        [SerializeField, Min(0)] private int hitScore = 5;

        [Tooltip("Extra score when that hit kills it (a killing hit scores hitScore + killScore).")]
        [SerializeField, Min(0)] private int killScore = 10;

        public Health Health { get; private set; }
        public KnockOut KnockOut { get; private set; }
        public EnemyMovement Movement { get; private set; }
        public Rigidbody2D Body { get; private set; }
        public bool IsGrabbed { get; private set; }

        /// <summary>True while faster than walk speed (MaxSpeed + FastSpeedTolerance): AI paused.</summary>
        public bool IsMovingFast { get; private set; }
        public float DespawnDelay => despawnDelay;
        public int HitScore => hitScore;
        public int KillScore => killScore;

        /// <summary>Base enemy: always grabbable (conscious or dead).</summary>
        public virtual bool CanBeGrabbed => true;

        protected virtual void Awake()
        {
            Body = GetComponent<Rigidbody2D>();
            Health = GetComponent<Health>();
            KnockOut = GetComponent<KnockOut>();
            Movement = GetComponent<EnemyMovement>();

            KnockOut.KnockedOut += RefreshMovement;
            KnockOut.Recovered += RefreshMovement;
            Health.Died += OnDied;
            RefreshMovement();
        }

        protected virtual void OnDestroy()
        {
            if (KnockOut != null)
            {
                KnockOut.KnockedOut -= RefreshMovement;
                KnockOut.Recovered -= RefreshMovement;
            }
            if (Health != null)
                Health.Died -= OnDied;
        }

        protected virtual void FixedUpdate()
        {
            bool fast = Body.linearVelocity.magnitude > Movement.MaxSpeed + FastSpeedTolerance;
            if (fast == IsMovingFast)
                return;
            IsMovingFast = fast;
            RefreshMovement();
        }

        public virtual void OnGrabbed()
        {
            IsGrabbed = true;
            KnockOut.SetPaused(true);
            RefreshMovement();
        }

        public virtual void OnReleased()
        {
            IsGrabbed = false;
            KnockOut.SetPaused(false);
            RefreshMovement();
        }

        private void RefreshMovement()
        {
            Movement.enabled = !KnockOut.IsKnockedOut && !IsGrabbed && !IsMovingFast;
        }

        private void OnDied()
        {
            Destroy(gameObject, despawnDelay);
        }
    }
}
