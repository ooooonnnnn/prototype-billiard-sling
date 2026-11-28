using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// World-space health bar: a child "Fill" quad whose X scale is the health fraction, anchored to
    /// its left edge. The fill's starting local X scale is the full bar width (the sprite must be
    /// 1 world unit wide at scale 1, e.g. Square.png). The bar never rotates.
    /// </summary>
    public class HealthBar : MonoBehaviour
    {
        [Tooltip("Health to display. Defaults to the Health on this object or a parent.")]
        [SerializeField] private Health health;

        [Tooltip("Fill quad, scaled along X by the health fraction. Defaults to the child named \"Fill\".")]
        [SerializeField] private Transform fill;

        private float fullWidth;
        private Vector3 fillBasePosition;

        /// <summary>Fraction currently shown by the fill (0..1).</summary>
        public float Fraction => fullWidth > 0f ? fill.localScale.x / fullWidth : 0f;

        private void Awake()
        {
            if (health == null)
                health = GetComponentInParent<Health>();
            if (fill == null)
                fill = transform.Find("Fill");

            fullWidth = fill.localScale.x;
            fillBasePosition = fill.localPosition;
            health.Damaged += OnDamaged;
        }

        private void Start() => Refresh();

        private void OnDestroy()
        {
            if (health != null)
                health.Damaged -= OnDamaged;
        }

        private void LateUpdate()
        {
            transform.rotation = Quaternion.identity;
        }

        private void OnDamaged(float amount) => Refresh();

        private void Refresh()
        {
            float fraction = Mathf.Clamp01(health.Fraction);
            Vector3 scale = fill.localScale;
            scale.x = fullWidth * fraction;
            fill.localScale = scale;

            Vector3 position = fillBasePosition;
            position.x -= fullWidth * (1f - fraction) * 0.5f;
            fill.localPosition = position;
        }
    }
}
