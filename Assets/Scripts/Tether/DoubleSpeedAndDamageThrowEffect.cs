using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Base enemy throw effect: the thrown body becomes twice as fast and deals double damage
    /// (until it drops below the fast-speed threshold, see <see cref="SlingDamage"/>).
    /// </summary>
    public class DoubleSpeedAndDamageThrowEffect : IThrowEffect
    {
        public const float SpeedMultiplier = 2f;
        public const float EffectDamageMultiplier = 2f;

        public void Apply(Rigidbody2D body, SlingDamage sling)
        {
            body.linearVelocity *= SpeedMultiplier;
            sling.EffectMultiplier *= EffectDamageMultiplier;
        }
    }
}
