using System.Collections.Generic;
using UnityEngine;

namespace BilliardSling.Tests
{
    /// <summary>Test-only IDamageable: records every damage amount it takes.</summary>
    public class TestDamageable : MonoBehaviour, IDamageable
    {
        public readonly List<float> Hits = new List<float>();

        public void TakeDamage(float amount) => Hits.Add(amount);
    }
}
