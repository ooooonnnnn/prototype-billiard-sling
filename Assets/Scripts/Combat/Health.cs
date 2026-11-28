using System;
using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Hit points. Implements <see cref="IDamageable"/>. Once health reaches zero the owner is dead and
    /// further damage is ignored.
    /// </summary>
    public class Health : MonoBehaviour, IDamageable
    {
        [Tooltip("Health at spawn.")]
        [SerializeField, Min(0.01f)] private float maxHealth = 100f;

        private float currentHealth;

        public float MaxHealth => maxHealth;
        public float CurrentHealth => currentHealth;
        public float Fraction => currentHealth / maxHealth;
        public bool IsDead { get; private set; }

        /// <summary>Raised after damage is applied, with the raw amount of that single hit.</summary>
        public event Action<float> Damaged;

        /// <summary>Raised once, when health reaches zero (after <see cref="Damaged"/>).</summary>
        public event Action Died;

        private void Awake()
        {
            currentHealth = maxHealth;
        }

        public void TakeDamage(float amount)
        {
            if (IsDead || amount <= 0f)
                return;

            currentHealth = Mathf.Max(0f, currentHealth - amount);
            Damaged?.Invoke(amount);

            if (currentHealth <= 0f)
            {
                IsDead = true;
                Died?.Invoke();
            }
        }
    }
}
