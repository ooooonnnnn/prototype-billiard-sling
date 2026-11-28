using UnityEngine;
using UnityEngine.InputSystem;

namespace BilliardSling
{
    /// <summary>
    /// Single place the game reads the mouse from (new Input System, <see cref="Mouse.current"/>).
    /// </summary>
    public static class MouseInput
    {
        /// <summary>True when a mouse device is present.</summary>
        public static bool IsAvailable => Mouse.current != null;

        /// <summary>
        /// World-space point under the cursor on the z = 0 plane, as seen by <paramref name="camera"/>.
        /// Returns false when there is no mouse or camera.
        /// </summary>
        public static bool TryGetWorldPosition(Camera camera, out Vector2 worldPosition)
        {
            worldPosition = default;
            Mouse mouse = Mouse.current;
            if (mouse == null || camera == null)
                return false;

            Vector2 screen = mouse.position.ReadValue();
            Vector3 world = camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -camera.transform.position.z));
            worldPosition = world;
            return true;
        }
    }
}
