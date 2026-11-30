using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// A plain physics object the tether can always grab. No health, no AI and no
    /// <see cref="IThrowEffectSource"/>: it deals damage only through <see cref="SlingDamage"/>
    /// (momentum-scaled, while held and after a fast throw), and a fast throw applies no effect.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class InanimateGrabbable : MonoBehaviour, IGrabbable
    {
        private Rigidbody2D body;

        public bool CanBeGrabbed => true;

        public Rigidbody2D Body => body != null ? body : body = GetComponent<Rigidbody2D>();

        public void OnGrabbed() { }

        public void OnReleased() { }
    }
}
