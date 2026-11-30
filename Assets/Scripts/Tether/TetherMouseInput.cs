using UnityEngine;
using UnityEngine.InputSystem;

namespace BilliardSling
{
    /// <summary>
    /// Drives the <see cref="Tether"/> from the left mouse button: press shoots toward the target
    /// <see cref="TetherAutoAim"/> picks (nothing to grab = toward the cursor), release reels back / throws.
    /// Leave it off (tests) to drive the tether through Press/Release.
    /// </summary>
    [RequireComponent(typeof(Tether), typeof(TetherAutoAim))]
    public class TetherMouseInput : MonoBehaviour
    {
        private Tether tether;
        private TetherAutoAim autoAim;

        private void Awake()
        {
            tether = GetComponent<Tether>();
            autoAim = GetComponent<TetherAutoAim>();
        }

        private void Update()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
                return;

            if (mouse.leftButton.wasPressedThisFrame && autoAim.TryGetAimPoint(out Vector2 aim))
                tether.Press(aim);
            if (mouse.leftButton.wasReleasedThisFrame)
                tether.Release();
        }
    }
}
