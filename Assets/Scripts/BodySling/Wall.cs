using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// A rectangular wall of the body sling scene. <see cref="Size"/> is the one place to resize it: it sets
    /// the root BoxCollider2D's size and the <c>Visual</c> child's scale together, in the Editor (when the
    /// field changes) and at runtime. The layer decides what it blocks: <c>Obstacle</c> blocks everything,
    /// <c>SlowWall</c> blocks the player and walking enemies but lets launched enemies through.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class Wall : MonoBehaviour
    {
        [Tooltip("Width and height of the wall (units). Sets the collider size and the Visual child's scale.")]
        [SerializeField] private Vector2 size = Vector2.one;

        [Tooltip("Child holding the sprite (a 1-unit square), scaled to Size.")]
        [SerializeField] private Transform visual;

        public Vector2 Size
        {
            get => size;
            set
            {
                size = value;
                Apply();
            }
        }

        private void Awake() => Apply();

#if UNITY_EDITOR
        private void OnValidate() => BoxSize.ApplyAfterValidate(this, Apply);
#endif

        private void Apply() => size = BoxSize.Apply(GetComponent<BoxCollider2D>(), visual, size);
    }
}
