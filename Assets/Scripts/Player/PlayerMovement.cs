using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Physics-driven cursor following: steers the Rigidbody2D toward the mouse world point with a
    /// capped acceleration, never steering above <see cref="maxSpeed"/>, and slows down linearly
    /// inside <see cref="arrivalRadius"/> so it settles on the target instead of orbiting it.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerMovement : MonoBehaviour
    {
        [Tooltip("Top speed in world units per second.")]
        [SerializeField, Min(0f)] private float maxSpeed = 6f;

        [Tooltip("Maximum change of velocity per second (units/s^2). High = snappy.")]
        [SerializeField, Min(0f)] private float acceleration = 60f;

        [Tooltip("Within this distance of the target the desired speed ramps down linearly to zero.")]
        [SerializeField, Min(0.001f)] private float arrivalRadius = 1.5f;

        [Tooltip("Within this distance of the target the player is considered arrived (desired speed 0).")]
        [SerializeField, Min(0f)] private float stopRadius = 0.01f;

        [Tooltip("Camera used to convert the cursor to a world point. Defaults to Camera.main.")]
        [SerializeField] private Camera worldCamera;

        private Rigidbody2D body;
        private Vector2? targetOverride;

        public float MaxSpeed => maxSpeed;
        public float Acceleration => acceleration;
        public float ArrivalRadius => arrivalRadius;
        public float StopRadius => stopRadius;

        /// <summary>
        /// Replaces the cursor as the movement target (used by tests). Pass null to follow the cursor again.
        /// </summary>
        public void SetTargetOverride(Vector2? target) => targetOverride = target;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            if (worldCamera == null)
                worldCamera = Camera.main;
        }

        private void FixedUpdate()
        {
            if (!TryGetTarget(out Vector2 target))
                return;

            Vector2 toTarget = target - body.position;
            float distance = toTarget.magnitude;

            Vector2 desiredVelocity = Vector2.zero;
            if (distance > stopRadius)
            {
                float speed = maxSpeed * Mathf.Min(1f, distance / arrivalRadius);
                desiredVelocity = toTarget / distance * speed;
            }

            // Move the velocity toward the desired one by at most acceleration * dt. Since both the
            // current (when <= maxSpeed) and desired velocities are within maxSpeed, the result is too.
            Vector2 deltaV = Vector2.ClampMagnitude(desiredVelocity - body.linearVelocity,
                acceleration * Time.fixedDeltaTime);
            body.AddForce(deltaV * body.mass, ForceMode2D.Impulse);
        }

        private bool TryGetTarget(out Vector2 target)
        {
            if (targetOverride.HasValue)
            {
                target = targetOverride.Value;
                return true;
            }
            return MouseInput.TryGetWorldPosition(worldCamera, out target);
        }
    }
}
