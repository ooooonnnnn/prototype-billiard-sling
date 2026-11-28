using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Base enemy: wires Health, KnockOut and EnemyMovement together and implements
    /// <see cref="IGrabbable"/>. The AI drives the body only while neither knocked out nor grabbed.
    /// While grabbed the knock-out timer is paused. Destroys itself <see cref="DespawnDelay"/>
    /// seconds after death. Damage goes to the <see cref="BilliardSling.Health"/> component
    /// (the IDamageable).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Health), typeof(KnockOut))]
    [RequireComponent(typeof(EnemyMovement))]
    public class Enemy : MonoBehaviour, IGrabbable
    {
        [Tooltip("Seconds between death and the enemy being removed.")]
        [SerializeField, Min(0f)] private float despawnDelay = 3f;

        public Health Health { get; private set; }
        public KnockOut KnockOut { get; private set; }
        public EnemyMovement Movement { get; private set; }
        public Rigidbody2D Body { get; private set; }
        public bool IsGrabbed { get; private set; }
        public float DespawnDelay => despawnDelay;

        /// <summary>Base enemy: grabbable only while knocked out (including dead).</summary>
        public virtual bool CanBeGrabbed => KnockOut.IsKnockedOut;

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
            Movement.enabled = !KnockOut.IsKnockedOut && !IsGrabbed;
        }

        private void OnDied()
        {
            Destroy(gameObject, despawnDelay);
        }
    }
}
