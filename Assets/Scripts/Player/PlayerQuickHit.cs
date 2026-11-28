using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BilliardSling
{
    /// <summary>
    /// Quick hit: on left click, hits everything on <see cref="hitMask"/> inside a circle of
    /// <see cref="radius"/> around the player. Each hit object gets one small knockback impulse away
    /// from the player and one <see cref="IDamageable.TakeDamage"/> call, then the hit is on cooldown.
    /// A white circle (the <see cref="flash"/> renderer) is shown over the area and fades out.
    /// </summary>
    public class PlayerQuickHit : MonoBehaviour
    {
        [Tooltip("Radius of the hit area around the player, in world units.")]
        [SerializeField, Min(0f)] private float radius = 1.5f;

        [Tooltip("Damage dealt to each target in the area, once per hit.")]
        [SerializeField, Min(0f)] private float damage = 10f;

        [Tooltip("Impulse (N·s) applied to each target's Rigidbody2D, directed away from the player.")]
        [SerializeField, Min(0f)] private float knockbackImpulse = 2f;

        [Tooltip("Seconds after a hit during which further clicks do nothing.")]
        [SerializeField, Min(0f)] private float cooldown = 0.4f;

        [Tooltip("Seconds the white flash stays visible; its alpha fades linearly to 0 over this time.")]
        [SerializeField, Min(0f)] private float flashDuration = 0.1f;

        [Tooltip("Layers that can be hit (Enemy).")]
        [SerializeField] private LayerMask hitMask;

        [Tooltip("White circle sprite shown over the hit area. Scaled to the radius on each hit.")]
        [SerializeField] private SpriteRenderer flash;

        private readonly List<Collider2D> overlaps = new List<Collider2D>();
        private readonly HashSet<IDamageable> damaged = new HashSet<IDamageable>();
        private readonly HashSet<Rigidbody2D> pushed = new HashSet<Rigidbody2D>();

        private Rigidbody2D body;
        private float lastHitTime = float.NegativeInfinity;
        private float flashTimeLeft;

        public float Radius => radius;
        public float Damage => damage;
        public float KnockbackImpulse => knockbackImpulse;
        public float Cooldown => cooldown;
        public float FlashDuration => flashDuration;

        /// <summary>Layers that can be hit. Set on the prefab; settable from code for tests.</summary>
        public LayerMask HitMask
        {
            get => hitMask;
            set => hitMask = value;
        }

        /// <summary>Flash renderer. Set on the prefab; settable from code for tests.</summary>
        public SpriteRenderer Flash
        {
            get => flash;
            set
            {
                flash = value;
                HideFlash();
            }
        }

        /// <summary>True while the hit is cooling down (clicks are ignored).</summary>
        public bool IsOnCooldown => Time.time - lastHitTime < cooldown;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            HideFlash();
        }

        private void Update()
        {
            UpdateFlash();

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                TryHit();
        }

        /// <summary>
        /// Performs the hit unless it is on cooldown. Called by the left mouse button; public so tests
        /// can trigger it. Returns true if the hit happened.
        /// </summary>
        public bool TryHit()
        {
            if (IsOnCooldown)
                return false;
            lastHitTime = Time.time;

            Vector2 center = body != null ? body.position : (Vector2)transform.position;

            var filter = new ContactFilter2D();
            filter.SetLayerMask(hitMask);
            filter.useTriggers = Physics2D.queriesHitTriggers;
            Physics2D.OverlapCircle(center, radius, filter, overlaps);

            damaged.Clear();
            pushed.Clear();
            foreach (Collider2D hit in overlaps)
            {
                if (hit == null || hit.transform.IsChildOf(transform))
                    continue; // never hit ourselves

                Rigidbody2D targetBody = hit.attachedRigidbody;
                if (targetBody != null && targetBody != body && pushed.Add(targetBody))
                {
                    Vector2 away = targetBody.position - center;
                    away = away.sqrMagnitude > 1e-8f ? away.normalized : Vector2.up;
                    targetBody.AddForce(away * knockbackImpulse, ForceMode2D.Impulse);
                }

                IDamageable target = hit.GetComponentInParent<IDamageable>();
                if (target != null && damaged.Add(target))
                    target.TakeDamage(damage);
            }
            overlaps.Clear();

            ShowFlash();
            return true;
        }

        private void ShowFlash()
        {
            if (flash == null)
                return;

            // Size the sprite so its world diameter equals 2 * radius, whatever the parent scale.
            Transform t = flash.transform;
            float spriteSize = flash.sprite != null ? flash.sprite.bounds.size.x : 1f;
            float parentScale = t.parent != null ? t.parent.lossyScale.x : 1f;
            if (spriteSize > 0f && parentScale != 0f)
            {
                float s = 2f * radius / (spriteSize * parentScale);
                t.localScale = new Vector3(s, s, 1f);
            }

            flashTimeLeft = flashDuration;
            SetFlashAlpha(1f);
            flash.enabled = flashDuration > 0f;
        }

        private void UpdateFlash()
        {
            if (flash == null || !flash.enabled)
                return;

            flashTimeLeft -= Time.deltaTime;
            if (flashTimeLeft <= 0f)
                HideFlash();
            else
                SetFlashAlpha(flashTimeLeft / flashDuration);
        }

        private void HideFlash()
        {
            flashTimeLeft = 0f;
            if (flash != null)
                flash.enabled = false;
        }

        private void SetFlashAlpha(float alpha)
        {
            Color c = flash.color;
            c.a = alpha;
            flash.color = c;
        }
    }
}
