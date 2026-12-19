using UnityEngine;
using UnityEngine.UI;

namespace BilliardSling
{
    /// <summary>
    /// Shows the scene's <see cref="MoneyWallet"/> total in a legacy <see cref="Text"/>, e.g. "Gold: 12".
    /// UI only: the money is kept by the wallet. Hidden in scenes without a wallet.
    /// </summary>
    public class GoldCounterText : MonoBehaviour
    {
        [Tooltip("Text showing the total. Empty = the Text on this object.")]
        [SerializeField] private Text text;

        private void Awake()
        {
            if (text == null)
                text = GetComponent<Text>();
        }

        private void Update()
        {
            if (text == null)
                return;
            MoneyWallet wallet = MoneyWallet.Current;
            text.enabled = wallet != null;
            if (wallet != null)
                text.text = "Gold: " + wallet.Total;
        }
    }
}
