using UnityEngine;
using UnityEngine.UI;

namespace BilliardSling
{
    /// <summary>
    /// Score number popping up where score was gained (root of a world-space canvas prefab).
    /// Coloured by the amount: <c>colorByScore.Evaluate(Min(1, amount / bestScoreForColor))</c>.
    /// Rises <see cref="RiseDistance"/> world units, linearly over its whole life; fully opaque for
    /// <see cref="UnfadedDuration"/> seconds, then fades out over <see cref="FadeTime"/> seconds and
    /// destroys itself. Scaled game time.
    /// </summary>
    public class ScorePopup : MonoBehaviour
    {
        [Tooltip("Text showing the amount.")]
        [SerializeField] private Text text;

        [Tooltip("Colour by score: evaluated at Min(1, amount / bestScoreForColor).")]
        [SerializeField] private Gradient colorByScore = new Gradient();

        [Tooltip("Amount that gets the gradient's end colour (and anything above it).")]
        [SerializeField, Min(1f)] private float bestScoreForColor = 15f;

        [Tooltip("World units the popup rises from where it was created, over its whole life.")]
        [SerializeField] private float riseDistance = 1.5f;

        [Tooltip("Seconds from creation until it starts fading.")]
        [SerializeField, Min(0f)] private float unfadedDuration = 0.6f;

        [Tooltip("Seconds the fade-out takes; destroyed at the end.")]
        [SerializeField, Min(0f)] private float fadeTime = 0.4f;

        private Vector3 startPosition;
        private Color baseColor = Color.white;

        public float RiseDistance => riseDistance;
        public float UnfadedDuration => unfadedDuration;
        public float FadeTime => fadeTime;
        public float Lifetime => unfadedDuration + fadeTime;
        public float Age { get; private set; }
        public int Amount { get; private set; }
        public Text Text => text;

        /// <summary>Gradient colour for an amount: gradient.Evaluate(Min(1, amount / best)).</summary>
        public static Color ColorFor(Gradient gradient, float amount, float bestScoreForColor)
        {
            float t = bestScoreForColor > 0f ? Mathf.Min(1f, amount / bestScoreForColor) : 1f;
            return gradient.Evaluate(Mathf.Max(0f, t));
        }

        /// <summary>Height above the start position at this age.</summary>
        public float RiseAt(float age) =>
            Lifetime > 0f ? riseDistance * Mathf.Clamp01(age / Lifetime) : riseDistance;

        /// <summary>Alpha at this age: 1 until unfadedDuration, then linearly to 0 over fadeTime.</summary>
        public float AlphaAt(float age)
        {
            if (age < unfadedDuration)
                return 1f;
            return fadeTime > 0f ? 1f - Mathf.Clamp01((age - unfadedDuration) / fadeTime) : 0f;
        }

        private void Awake()
        {
            startPosition = transform.position;
        }

        /// <summary>Sets the number and its colour. Called by <see cref="ScoreKeeper"/> right after spawning.</summary>
        public void Show(int amount)
        {
            Amount = amount;
            baseColor = ColorFor(colorByScore, amount, bestScoreForColor);
            if (text != null)
                text.text = amount.ToString();
            Apply();
        }

        private void Update()
        {
            Age += Time.deltaTime;
            Apply();
            if (Age >= Lifetime)
                Destroy(gameObject);
        }

        private void Apply()
        {
            transform.position = startPosition + Vector3.up * RiseAt(Age);
            if (text != null)
            {
                Color c = baseColor;
                c.a *= AlphaAt(Age);
                text.color = c;
            }
        }
    }
}
