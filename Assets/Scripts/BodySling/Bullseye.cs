using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// A small solid target (body sling variation), a thin rectangle on the Obstacle layer: enemies bounce off it like
    /// off any wall and the player's flight ends on it. A flying enemy (also a flying corpse) touching
    /// it pays out <see cref="payoutAmount"/> money in <see cref="payoutPieces"/> drops on the enemy's side
    /// (see <see cref="PayoutPoint"/>) and turns it
    /// off for <see cref="cooldown"/> seconds. Walking enemies and the player never pay.
    /// <see cref="Size"/> sets the root BoxCollider2D and the <c>Visual</c> scale together (like <see cref="Wall"/>).
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class Bullseye : MonoBehaviour
    {
        [Tooltip("Length and thickness of the rectangle (units). Sets the collider size and the Visual child's scale.")]
        [SerializeField] private Vector2 size = new Vector2(0.25f, 0.08f);

        [Tooltip("Money paid out per hit.")]
        [SerializeField, Min(1)] private int payoutAmount = 5;

        [Tooltip("Drops each payout is split into.")]
        [SerializeField, Min(1)] private int payoutPieces = 3;

        [Tooltip("Seconds it stays off after a hit.")]
        [SerializeField, Min(0f)] private float cooldown = 3f;

        [Tooltip("MoneyDrop.prefab.")]
        [SerializeField] private MoneyDrop dropPrefab;

        [Tooltip("Sprite showing the state (a 1-unit square), scaled to Size.")]
        [SerializeField] private SpriteRenderer visual;

        [SerializeField] private Color activeColor = new Color(1f, 0.33f, 0.27f, 1f);

        [Tooltip("Colour while off.")]
        [SerializeField] private Color inactiveColor = new Color(0.4f, 0.2f, 0.2f, 1f);

        private const float PayoutMargin = 0.02f;

        private Collider2D target;
        private float offTime;

        public bool IsActive => offTime <= 0f;

        public Vector2 Size
        {
            get => size;
            set
            {
                size = value;
                ApplySize();
            }
        }

        private void Awake()
        {
            target = GetComponent<BoxCollider2D>();
            ApplySize();
            Refresh();
        }

#if UNITY_EDITOR
        private void OnValidate() => BoxSize.ApplyAfterValidate(this, ApplySize);
#endif

        private void ApplySize() =>
            size = BoxSize.Apply(GetComponent<BoxCollider2D>(), visual != null ? visual.transform : null, size);

        private void OnEnable() => BodySlingEnemy.WallTouched += OnWallTouched;

        private void OnDisable() => BodySlingEnemy.WallTouched -= OnWallTouched;

        private void Update()
        {
            if (offTime <= 0f)
                return;
            offTime -= Time.deltaTime;
            if (offTime <= 0f)
                Refresh();
        }

        private void OnWallTouched(BodySlingEnemy enemy, Collider2D wall)
        {
            if (wall != target || !IsActive || enemy.State != BodySlingEnemy.EnemyState.Launched)
                return;
            MoneyDrop.Spawn(dropPrefab, PayoutPoint(enemy.Position), payoutAmount, payoutPieces);
            offTime = cooldown;
            Refresh();
        }

        /// <summary>
        /// Where a hit from an enemy centred at <paramref name="enemyCentre"/> pays out: the point of the
        /// collider closest to it, moved toward it by a drop's radius plus a margin, so no piece starts inside
        /// the bullseye or a wall it is embedded in.
        /// </summary>
        public Vector2 PayoutPoint(Vector2 enemyCentre)
        {
            Collider2D box = target != null ? target : GetComponent<BoxCollider2D>();
            Vector2 surface = box.ClosestPoint(enemyCentre);
            Vector2 outward = enemyCentre - surface;
            if (outward.sqrMagnitude < 1e-8f)
                outward = enemyCentre - (Vector2)box.bounds.center;
            outward = outward.sqrMagnitude > 1e-8f ? outward.normalized : Vector2.up;
            float clearance = (dropPrefab != null ? dropPrefab.Radius : 0f) + PayoutMargin;
            return surface + outward * clearance;
        }

        private void Refresh()
        {
            if (visual != null)
                visual.color = IsActive ? activeColor : inactiveColor;
        }
    }
}
