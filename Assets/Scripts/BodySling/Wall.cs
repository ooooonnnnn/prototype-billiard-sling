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
        private const float MinSize = 0.01f;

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
        private void OnValidate()
        {
            // Changing other components inside OnValidate is not allowed; do it right after.
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this != null)
                    Apply();
            };
        }
#endif

        private void Apply()
        {
            size = new Vector2(Mathf.Max(MinSize, size.x), Mathf.Max(MinSize, size.y));

            var box = GetComponent<BoxCollider2D>();
            if (box.size != size || box.offset != Vector2.zero)
            {
                box.size = size;
                box.offset = Vector2.zero;
                RecordChange(box);
            }

            var scale = new Vector3(size.x, size.y, 1f);
            if (visual != null && visual.localScale != scale)
            {
                visual.localScale = scale;
                RecordChange(visual);
            }
        }

        private static void RecordChange(Object changed)
        {
#if UNITY_EDITOR
            if (Application.isPlaying)
                return;
            UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(changed);
            UnityEditor.EditorUtility.SetDirty(changed);
#endif
        }
    }
}
