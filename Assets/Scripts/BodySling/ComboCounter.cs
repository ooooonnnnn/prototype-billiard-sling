using UnityEngine;
using UnityEngine.UI;

namespace BilliardSling
{
    /// <summary>
    /// Huge faint number in the arena's centre counting the bounces of the current chain (enemy to
    /// enemy and enemy to wall). A chain starts with the player's flight and ends once no enemy is
    /// launched and the flight must be over; the number then turns white, stays for
    /// <see cref="endHold"/> seconds and fades out. Each bounce pulses it, long chains make it grow
    /// and tremble. The number's local units are reference pixels (28 per world unit).
    /// </summary>
    [DefaultExecutionOrder(20)] // after the player and the enemies, so a hit on a flight's last frame still counts
    public class ComboCounter : MonoBehaviour
    {
        private const int MaxGrowthBounces = 35;
        private const float FlashShareOfFade = 0.30f;
        private const float LinearBlendExponent = 1.8f;

        [Tooltip("Object moved (tremble) and scaled (pulse, growth); hidden while there is nothing to show.")]
        [SerializeField] private RectTransform number;
        [Tooltip("The number itself.")]
        [SerializeField] private Text fill;
        [Tooltip("Same text, invisible: marks the number's inside so that the outline stays out of it (stencil).")]
        [SerializeField] private Text mask;
        [Tooltip("Same text with an Outline effect, drawn only around the number.")]
        [SerializeField] private Text outline;

        [Header("Chain")]
        [Tooltip("Longest possible player flight, seconds: the chain can't end earlier than this after the launch.")]
        [SerializeField, Min(0f)] private float maxFlightTime = 0.45f;
        [Tooltip("Seconds the final number stays before fading.")]
        [SerializeField, Min(0f)] private float endHold = 1f;
        [Tooltip("Seconds the fade takes.")]
        [SerializeField, Min(0.01f)] private float fadeTime = 0.68f;

        [Header("Look")]
        [Tooltip("Number colour during the chain (its alpha is ignored).")]
        [SerializeField] private Color chainColor = new Color32(0xb4, 0xf7, 0xe6, 0xff);
        [Tooltip("Number colour once the chain has ended (its alpha is ignored).")]
        [SerializeField] private Color endColor = Color.white;
        [Tooltip("Number alpha: x = base, y = added by a pulse, z = added by the flash when the chain ends (as perceived, in gamma space).")]
        [SerializeField] private Vector3 fillAlpha = new Vector3(0.18f, 0.13f, 0.70f);
        [Tooltip("Outline alpha: x = base, y = added by a pulse, z = added by the flash when the chain ends (as perceived, in gamma space).")]
        [SerializeField] private Vector3 outlineAlpha = new Vector3(0.14f, 0.16f, 0.30f);
        [Tooltip("Seconds a bounce's pulse lasts.")]
        [SerializeField, Min(0.01f)] private float pulseTime = 0.22f;
        [Tooltip("Added scale at the peak of a pulse.")]
        [SerializeField, Min(0f)] private float pulseScale = 0.08f;
        [Tooltip("Added scale per bounce after the first, for at most 35 bounces.")]
        [SerializeField, Min(0f)] private float growthPerBounce = 0.021f;
        [Tooltip("Constant tremble added per 5 bounces, pixels (28 = 1 unit).")]
        [SerializeField, Min(0f)] private float tremble = 1.35f;

        private float flightStartTime;
        private float lastBounceTime;
        private float endTime;

        /// <summary>Bounces counted in the current (or last, still visible) chain.</summary>
        public int Count { get; private set; }
        public bool IsChainActive { get; private set; }
        public bool IsVisible => number.gameObject.activeSelf;

        private void OnEnable()
        {
            BodySlingEvents.FlightStarted += OnFlightStarted;
            BodySlingEvents.Bounced += OnBounced;
            Hide();
        }

        private void OnDisable()
        {
            BodySlingEvents.FlightStarted -= OnFlightStarted;
            BodySlingEvents.Bounced -= OnBounced;
        }

        private void OnFlightStarted()
        {
            IsChainActive = true;
            flightStartTime = Time.time;
            Hide();
        }

        private void OnBounced()
        {
            if (!IsChainActive)
                return;
            Count++;
            lastBounceTime = Time.time;
            fill.text = mask.text = outline.text = Count.ToString();
            number.gameObject.SetActive(true);
        }

        private void Hide()
        {
            Count = 0;
            number.gameObject.SetActive(false);
        }

        private void Update()
        {
            bool flightOver = Time.time >= flightStartTime + maxFlightTime;
            if (IsChainActive && flightOver && !BodySlingEnemy.AnyLaunched)
            {
                IsChainActive = false;
                endTime = Time.time;
            }

            if (!IsVisible)
                return;
            if (!IsChainActive && Time.time >= endTime + endHold + fadeTime)
                Hide();
            else
                Draw(Time.time);
        }

        private void Draw(float time)
        {
            float endAge = IsChainActive ? 0f : time - endTime;
            float pulse = IsChainActive ? Square(Mathf.Clamp01(1f - (time - lastBounceTime) / pulseTime)) : 0f;
            float flash = IsChainActive ? 0f : Square(Mathf.Clamp01(1f - endAge / (fadeTime * FlashShareOfFade)));
            float visibility = Square(1f - Mathf.Clamp01((endAge - endHold) / fadeTime));

            // Every 5 bounces tremble more; from stage 7 on ever more slowly.
            int stage = Count / 5;
            float trembleStage = stage <= 7 ? stage : 7f + 7f * (1f - 7f / stage);
            float ambient = IsChainActive ? trembleStage * tremble : 0f;
            float kick = pulse * (7f + trembleStage * 0.9f);
            number.anchoredPosition = new Vector2(
                Mathf.Sin(time * 53f) * (ambient + kick),
                Mathf.Sin(time * 67f + 1.7f) * (ambient * 0.75f + kick * 0.67f));

            float scale = 1f + Mathf.Min(MaxGrowthBounces, Count - 1) * growthPerBounce + pulse * pulseScale;
            number.localScale = new Vector3(scale, scale, 1f);

            var weights = new Vector3(1f, pulse, flash);
            fill.color = WithAlpha(IsChainActive ? chainColor : endColor, visibility * Vector3.Dot(fillAlpha, weights));
            outline.color = WithAlpha(Color.white, visibility * Vector3.Dot(outlineAlpha, weights));
        }

        private static float Square(float value) => value * value;

        /// <summary>
        /// The alphas are meant for blending in gamma space, like the reference; this project blends in
        /// linear space, where the same alpha would look much brighter on a dark background. The exponent
        /// reproduces the reference's brightness there to within a few percent.
        /// </summary>
        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = Mathf.Pow(alpha, LinearBlendExponent);
            return color;
        }
    }
}
