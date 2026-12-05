using UnityEngine;
using UnityEngine.UI;

namespace BilliardSling
{
    /// <summary>
    /// Keeps the score. Listens to <see cref="ScoreEvents.ScoreGained"/>: adds the amount to the
    /// total (starts at 0), shows the total in <see cref="scoreText"/> and spawns a
    /// <see cref="ScorePopup"/> at the event's world position.
    /// </summary>
    public class ScoreKeeper : MonoBehaviour
    {
        [Tooltip("Text showing the total score (top centre of the screen).")]
        [SerializeField] private Text scoreText;

        [Tooltip("Popup spawned at the world position of every score gain.")]
        [SerializeField] private ScorePopup popupPrefab;

        public int Score { get; private set; }

        private void Awake()
        {
            Refresh();
        }

        private void OnEnable()
        {
            ScoreEvents.ScoreGained += OnScoreGained;
        }

        private void OnDisable()
        {
            ScoreEvents.ScoreGained -= OnScoreGained;
        }

        private void OnScoreGained(int amount, Vector2 worldPosition)
        {
            Score += amount;
            Refresh();
            if (popupPrefab != null)
                Instantiate(popupPrefab, worldPosition, Quaternion.identity).Show(amount);
        }

        private void Refresh()
        {
            if (scoreText != null)
                scoreText.text = Score.ToString();
        }
    }
}
