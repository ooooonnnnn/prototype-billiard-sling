using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Put on the base enemy (same GameObject as its IGrabbable): its throw effect is
    /// <see cref="DoubleSpeedAndDamageThrowEffect"/>.
    /// </summary>
    public class BaseEnemyThrowEffectSource : MonoBehaviour, IThrowEffectSource
    {
        private static readonly IThrowEffect Effect = new DoubleSpeedAndDamageThrowEffect();

        public IThrowEffect ThrowEffect => Effect;
    }
}
