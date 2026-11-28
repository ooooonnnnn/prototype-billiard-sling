using UnityEngine;

namespace BilliardSling.Tests
{
    /// <summary>Test-only <see cref="IDamageable"/> that records the damage it receives.</summary>
    public class TestDamageable : MonoBehaviour, IDamageable
    {
        public int HitCount { get; private set; }
        public float TotalDamage { get; private set; }

        public void TakeDamage(float amount)
        {
            HitCount++;
            TotalDamage += amount;
        }
    }
}
