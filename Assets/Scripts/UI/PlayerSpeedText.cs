using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace BilliardSling
{
    /// <summary>
    /// Shows the player's current speed (its Rigidbody2D linear velocity magnitude) in a legacy
    /// <see cref="Text"/>, e.g. "Speed: 5.3", updated every frame. If no body is assigned it uses
    /// the Rigidbody2D of the object tagged "Player".
    /// </summary>
    public class PlayerSpeedText : MonoBehaviour
    {
        [Tooltip("Text showing the speed. Empty = the Text on this object.")]
        [SerializeField] private Text text;

        [Tooltip("Body whose speed is shown. Empty = the Rigidbody2D of the object tagged \"Player\".")]
        [SerializeField] private Rigidbody2D body;

        private void Awake()
        {
            if (text == null)
                text = GetComponent<Text>();
        }

        private void Update()
        {
            if (body == null)
            {
                GameObject player = GameObject.FindWithTag("Player");
                if (player != null)
                    body = player.GetComponent<Rigidbody2D>();
            }

            if (text == null || body == null)
                return;

            text.text = "Speed: " + body.linearVelocity.magnitude.ToString("0.0", CultureInfo.InvariantCulture);
        }
    }
}
