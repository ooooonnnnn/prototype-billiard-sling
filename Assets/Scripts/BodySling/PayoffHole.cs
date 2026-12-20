using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// A hole in the floor (body sling variation). Every body sling enemy (walking, flying or a
    /// flying corpse) whose centre comes within <see cref="radius"/> is removed (no score, no death)
    /// and tallied; the player is never affected. When the tally reaches <see cref="threshold"/> it
    /// pays out <see cref="payoutAmount"/> money in <see cref="payoutPieces"/> drops at its centre,
    /// once, and becomes inactive: objects then pass over it.
    /// </summary>
    [DefaultExecutionOrder(20)] // after the enemies have moved this frame
    public class PayoffHole : MonoBehaviour
    {
        [Tooltip("Radius of the hole; an enemy whose centre is inside it falls in.")]
        [SerializeField, Min(0.01f)] private float radius = 1f;

        [Tooltip("Enemies swallowed before it pays out and closes.")]
        [SerializeField, Min(1)] private int threshold = 5;

        [Tooltip("Money paid out at the threshold.")]
        [SerializeField, Min(1)] private int payoutAmount = 20;

        [Tooltip("Drops the payout is split into.")]
        [SerializeField, Min(1)] private int payoutPieces = 5;

        [Tooltip("MoneyDrop.prefab.")]
        [SerializeField] private MoneyDrop dropPrefab;

        [Tooltip("Circle sprite of the hole (scaled to the radius).")]
        [SerializeField] private SpriteRenderer visual;

        [SerializeField] private Color activeColor = new Color(0.03f, 0.04f, 0.07f, 1f);

        [Tooltip("Colour once it has paid out.")]
        [SerializeField] private Color inactiveColor = new Color(0.03f, 0.04f, 0.07f, 0.35f);

        public int Tally { get; private set; }
        public int Threshold => threshold;
        public bool IsActive => Tally < threshold;
        public float Radius => radius;

        /// <summary>Raised after the tally changes (after the payout, on the swallow that reaches the threshold).</summary>
        public event System.Action TallyChanged;

        private void Awake() => Refresh();

        private void OnValidate() => Refresh();

        private void Update()
        {
            if (!IsActive)
                return;
            Vector2 centre = transform.position;
            var enemies = BodySlingEnemy.Active;
            for (int i = enemies.Count - 1; i >= 0 && IsActive; i--)
            {
                if (i >= enemies.Count)
                    continue;
                BodySlingEnemy enemy = enemies[i];
                if (Vector2.Distance(enemy.Position, centre) < radius)
                    Swallow(enemy);
            }
        }

        private void Swallow(BodySlingEnemy enemy)
        {
            // Deactivated first, so it leaves BodySlingEnemy.Active now; the spawner refills once it is destroyed.
            enemy.gameObject.SetActive(false);
            Destroy(enemy.gameObject);
            Tally++;
            if (!IsActive)
            {
                MoneyDrop.Spawn(dropPrefab, transform.position, payoutAmount, payoutPieces);
                Refresh();
            }
            TallyChanged?.Invoke();
        }

        private void Refresh()
        {
            if (visual == null)
                return;
            visual.transform.localScale = Vector3.one * (2f * radius); // the Circle sprite is 1 unit across
            visual.color = IsActive ? activeColor : inactiveColor;
        }
    }
}
