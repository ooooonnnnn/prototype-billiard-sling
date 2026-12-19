using System.Collections.Generic;
using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Flat glue puddle on the floor (body sling variation). Any contact with a body sling enemy
    /// (walking or flying, alone or in a group; never the player) glues it: an enemy alone becomes
    /// sticky with capacity <see cref="stickCount"/>, a group of k gets capacity stickCount + k (see
    /// BodySlingEnemy.Glue.cs). The puddle then disappears for <see cref="cooldown"/> seconds.
    /// Contacts are distance tests in every physics step (before the engine moves the enemies), so a
    /// flying enemy can't skip it.
    /// </summary>
    public class GluePuddle : MonoBehaviour
    {
        private static readonly List<GluePuddle> puddles = new List<GluePuddle>();

        [Tooltip("n: a glued enemy sticks to others until its group has n members (a glued group of k: n + k).")]
        [SerializeField, Min(1)] private int stickCount = 3;

        [Tooltip("Seconds the puddle is gone after gluing something.")]
        [SerializeField, Min(0f)] private float cooldown = 5f;

        [Tooltip("Internal launch speed of the members when the player's body bursts a stuck group, units/s.")]
        [SerializeField, Min(0f)] private float burstSpeed = 25f;

        [Tooltip("Radius of the puddle, units.")]
        [SerializeField, Min(0.01f)] private float radius = 1f;

        [Tooltip("Circle sprite, scaled to the radius and hidden during the cooldown.")]
        [SerializeField] private Transform visual;

        private float readyTime;
        private Color glueColor = BodySlingEnemy.DefaultGlueColor;

        public int StickCount => stickCount;
        public float Cooldown => cooldown;
        public float BurstSpeed => burstSpeed;
        public float Radius => radius;

        /// <summary>False while the puddle is gone (cooldown).</summary>
        public bool IsReady { get; private set; } = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => puddles.Clear();

        private void Awake()
        {
            ApplyRadius();
            if (visual != null && visual.TryGetComponent(out SpriteRenderer sprite))
                glueColor = sprite.color; // glued enemies take this tint
        }

        private void OnValidate() => ApplyRadius();

        private void OnEnable() => puddles.Add(this);

        private void OnDisable() => puddles.Remove(this);

        private void Update()
        {
            if (!IsReady && Time.time >= readyTime)
                SetReady(true);
        }

        private void ApplyRadius()
        {
            if (visual != null)
                visual.localScale = new Vector3(radius * 2f, radius * 2f, 1f);
        }

        private void SetReady(bool ready)
        {
            IsReady = ready;
            if (visual != null)
                visual.gameObject.SetActive(ready);
        }

        /// <summary>Called by the enemies once per physics step.</summary>
        internal static void CheckAll(IReadOnlyList<BodySlingEnemy> enemies)
        {
            foreach (GluePuddle puddle in puddles)
            {
                if (!puddle.IsReady)
                    continue;
                Vector2 center = puddle.transform.position;
                foreach (BodySlingEnemy enemy in enemies)
                {
                    if (enemy.State == BodySlingEnemy.EnemyState.Dead
                        || Vector2.Distance(center, enemy.Position) >= puddle.radius + enemy.Radius)
                        continue;
                    enemy.Glue(puddle.stickCount, puddle.burstSpeed, puddle.glueColor);
                    puddle.readyTime = Time.time + puddle.cooldown;
                    puddle.SetReady(false);
                    break;
                }
            }
        }
    }
}
