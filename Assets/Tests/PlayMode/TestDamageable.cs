using System.Collections.Generic;
using UnityEngine;

namespace BilliardSling.Tests
{
    /// <summary>Test-only <see cref="IDamageable"/> that records the damage it receives.</summary>
    public class TestDamageable : MonoBehaviour, IDamageable
    {
        public int HitCount { get; private set; }
        public float TotalDamage { get; private set; }

        /// <summary>Every damage amount received, in order.</summary>
        public readonly List<float> Hits = new List<float>();

        public void TakeDamage(float amount)
        {
            HitCount++;
            TotalDamage += amount;
            Hits.Add(amount);
        }
    }
}
