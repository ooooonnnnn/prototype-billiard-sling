using System;
using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Knock-out state. Death knocks out permanently (sprite tinted dark blue). The non-lethal
    /// knock-out ("stun") is DISABLED (see <see cref="StunEnabled"/>), code kept: when enabled, a
    /// single hit of at least <see cref="KnockOutThreshold"/> knocks out for
    /// <see cref="KnockOutDuration"/> seconds. The recovery timer can be paused (e.g. while grabbed)
    /// and resumes where it left off.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class KnockOut : MonoBehaviour
    {
        /// <summary>
        /// Non-lethal knock-out from big hits. Disabled in code (not a user option); set to true to
        /// bring the stun back. Death still knocks out permanently either way.
        /// </summary>
        public static readonly bool StunEnabled = false;

        [Tooltip("A single hit dealing at least this much damage knocks out (stun currently disabled in code).")]
        [SerializeField, Min(0f)] private float knockOutThreshold = 30f;

        [Tooltip("Seconds a non-lethal knock-out lasts before recovering.")]
        [SerializeField, Min(0f)] private float knockOutDuration = 2f;

        [Tooltip("Sprite tint while knocked out.")]
        [SerializeField] private Color knockedOutColor = new Color(0.08f, 0.1f, 0.35f, 1f);

        [Tooltip("Sprite to tint (on the prefab: the body's \"Visual\" child). If empty, the SpriteRenderer on this object.")]
        [SerializeField] private SpriteRenderer spriteRenderer;

        private Health health;
        private Color originalColor;
        private float remaining;
        private bool paused;

        public float KnockOutThreshold => knockOutThreshold;
        public float KnockOutDuration => knockOutDuration;
        public Color KnockedOutColor => knockedOutColor;
        public bool IsKnockedOut { get; private set; }

        /// <summary>True once dead: knocked out for good.</summary>
        public bool IsPermanent { get; private set; }

        /// <summary>Seconds left before recovery (meaningless while not knocked out or permanent).</summary>
        public float RemainingTime => remaining;

        public event Action KnockedOut;
        public event Action Recovered;

        private void Awake()
        {
            health = GetComponent<Health>();
            if (spriteRenderer == null)
                spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer != null)
                originalColor = spriteRenderer.color;

            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        private void OnDestroy()
        {
            if (health != null)
            {
                health.Damaged -= OnDamaged;
                health.Died -= OnDied;
            }
        }

        /// <summary>Pauses / resumes the recovery countdown.</summary>
        public void SetPaused(bool value) => paused = value;

        private void OnDamaged(float amount)
        {
            if (StunEnabled && amount >= knockOutThreshold)
                Begin();
        }

        private void OnDied()
        {
            IsPermanent = true;
            Begin();
        }

        private void Begin()
        {
            bool wasKnockedOut = IsKnockedOut;
            IsKnockedOut = true;
            remaining = knockOutDuration;
            if (spriteRenderer != null)
                spriteRenderer.color = knockedOutColor;
            if (!wasKnockedOut)
                KnockedOut?.Invoke();
        }

        private void Update()
        {
            if (!IsKnockedOut || IsPermanent || paused)
                return;

            remaining -= Time.deltaTime;
            if (remaining <= 0f)
                Recover();
        }

        private void Recover()
        {
            IsKnockedOut = false;
            if (spriteRenderer != null)
                spriteRenderer.color = originalColor;
            Recovered?.Invoke();
        }
    }
}
