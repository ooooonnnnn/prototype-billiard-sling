using System;
using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// The money collected in this scene (one per scene, gameplay object, no UI). Collected drops are
    /// credited to the enabled wallet; <see cref="GoldCounterText"/> shows its total.
    /// </summary>
    public class MoneyWallet : MonoBehaviour
    {
        /// <summary>The enabled wallet of the scene, or null.</summary>
        public static MoneyWallet Current { get; private set; }

        public int Total { get; private set; }

        /// <summary>Raised with the new total after every credit.</summary>
        public event Action<int> Changed;

        // Domain reload is off in this project, so statics survive between Play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Current = null;

        private void OnEnable() => Current = this;

        private void OnDisable()
        {
            if (Current == this)
                Current = null;
        }

        public void Add(int amount)
        {
            if (amount <= 0)
                return;
            Total += amount;
            Changed?.Invoke(Total);
        }

        /// <summary>Adds to the current wallet; without one the amount is lost.</summary>
        public static void Credit(int amount)
        {
            if (Current != null)
                Current.Add(amount);
        }
    }
}
