using System;
using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Shared score contract. Anything that earns score calls <see cref="Gain"/>;
    /// the score system listens to <see cref="ScoreGained"/>.
    /// </summary>
    public static class ScoreEvents
    {
        /// <summary>Raised with the amount gained (> 0) and the world position where it happened.</summary>
        public static event Action<int, Vector2> ScoreGained;

        public static void Gain(int amount, Vector2 worldPosition)
        {
            if (amount > 0)
                ScoreGained?.Invoke(amount, worldPosition);
        }
    }
}
