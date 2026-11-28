using UnityEngine;
using UnityEngine.InputSystem;

namespace BilliardSling
{
    /// <summary>
    /// Drives the <see cref="Tether"/> from the right mouse button: press shoots toward the cursor,
    /// release reels back / throws. Leave it off (tests) to drive the tether through Press/Release.
    /// </summary>
    [RequireComponent(typeof(Tether))]
    public class TetherMouseInput : MonoBehaviour
    {
        [Tooltip("Camera used to convert the cursor to a world point. Defaults to Camera.main.")]
        [SerializeField] private Camera worldCamera;

        private Tether tether;

        private void Awake()
        {
            tether = GetComponent<Tether>();
            if (worldCamera == null)
                worldCamera = Camera.main;
        }

        private void Update()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
                return;

            if (mouse.rightButton.wasPressedThisFrame && MouseInput.TryGetWorldPosition(worldCamera, out Vector2 aim))
                tether.Press(aim);
            if (mouse.rightButton.wasReleasedThisFrame)
                tether.Release();
        }
    }
}
