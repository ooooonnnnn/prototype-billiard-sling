using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Keeps a root BoxCollider2D and a <c>Visual</c> child (a 1-unit square sprite) at one size: used by
    /// the components that expose a <c>size</c> field (<see cref="Wall"/>, <see cref="Bullseye"/>).
    /// </summary>
    public static class BoxSize
    {
        private const float MinSize = 0.01f;

        /// <summary>Clamps <paramref name="size"/> and applies it to the collider and the visual's scale.</summary>
        public static Vector2 Apply(BoxCollider2D box, Transform visual, Vector2 size)
        {
            size = new Vector2(Mathf.Max(MinSize, size.x), Mathf.Max(MinSize, size.y));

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
            return size;
        }

#if UNITY_EDITOR
        /// <summary>Re-applies right after OnValidate (changing other components inside it is not allowed).</summary>
        public static void ApplyAfterValidate(MonoBehaviour owner, System.Action apply)
        {
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (owner != null)
                    apply();
            };
        }
#endif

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
