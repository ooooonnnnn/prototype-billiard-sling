using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// A small solid target (body sling variation) on the Obstacle layer: enemies bounce off it like
    /// off any wall and the player's flight ends on it. A flying enemy (also a flying corpse) touching
    /// it pays out <see cref="payoutAmount"/> money in <see cref="payoutPieces"/> drops and turns it
    /// off for <see cref="cooldown"/> seconds. Walking enemies and the player never pay.
    /// </summary>
    [RequireComponent(typeof(CircleCollider2D))]
    public class Bullseye : MonoBehaviour
    {
        [Tooltip("Money paid out per hit.")]
        [SerializeField, Min(1)] private int payoutAmount = 5;

        [Tooltip("Drops each payout is split into.")]
        [SerializeField, Min(1)] private int payoutPieces = 3;

        [Tooltip("Seconds it stays off after a hit.")]
        [SerializeField, Min(0f)] private float cooldown = 3f;

        [Tooltip("MoneyDrop.prefab.")]
        [SerializeField] private MoneyDrop dropPrefab;

        [Tooltip("Sprite showing the state.")]
        [SerializeField] private SpriteRenderer visual;

        [SerializeField] private Color activeColor = new Color(1f, 0.33f, 0.27f, 1f);

        [Tooltip("Colour while off.")]
        [SerializeField] private Color inactiveColor = new Color(0.4f, 0.2f, 0.2f, 1f);

        private Collider2D target;
        private float offTime;

        public bool IsActive => offTime <= 0f;

        private void Awake()
        {
            target = GetComponent<CircleCollider2D>();
            Refresh();
        }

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
            MoneyDrop.Spawn(dropPrefab, transform.position, payoutAmount, payoutPieces);
            offTime = cooldown;
            Refresh();
        }

        private void Refresh()
        {
            if (visual != null)
                visual.color = IsActive ? activeColor : inactiveColor;
        }
    }
}
