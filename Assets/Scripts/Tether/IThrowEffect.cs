using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Strategy applied once to a slung body when it is thrown (tether released) faster than the
    /// fast-speed threshold. Each enemy subtype provides its own through <see cref="IThrowEffectSource"/>.
    /// </summary>
    public interface IThrowEffect
    {
        void Apply(Rigidbody2D body, SlingDamage sling);
    }
}
