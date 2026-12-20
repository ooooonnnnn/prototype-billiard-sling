using UnityEngine;
using UnityEngine.UI;

namespace BilliardSling
{
    /// <summary>
    /// Shows a <see cref="PayoffHole"/>'s tally against its threshold, e.g. "3/5", in a legacy
    /// <see cref="Text"/> on a world-space canvas centred on the hole. UI only: the hole keeps the
    /// tally. Scales with the hole's radius and takes <see cref="inactiveColor"/> once the hole has
    /// paid out.
    /// </summary>
    public class PayoffHoleCounterText : MonoBehaviour
    {
        [Tooltip("The hole whose tally is shown. Empty = the PayoffHole on a parent.")]
        [SerializeField] private PayoffHole hole;

        [Tooltip("Text showing the tally. Empty = the Text on this object.")]
        [SerializeField] private Text text;

        [Tooltip("Scale of this object per unit of the hole's radius.")]
        [SerializeField, Min(0.0001f)] private float scalePerRadius = 0.01f;

        [SerializeField] private Color activeColor = Color.white;

        [Tooltip("Colour once the hole has paid out.")]
        [SerializeField] private Color inactiveColor = new Color(1f, 1f, 1f, 0.35f);

        private void Awake()
        {
            if (hole == null)
                hole = GetComponentInParent<PayoffHole>();
            if (text == null)
                text = GetComponent<Text>();
        }

        private void OnEnable()
        {
            if (hole != null)
                hole.TallyChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (hole != null)
                hole.TallyChanged -= Refresh;
        }

        private void Refresh()
        {
            if (hole == null || text == null)
                return;
            transform.localScale = Vector3.one * (scalePerRadius * hole.Radius);
            text.text = hole.Tally + "/" + hole.Threshold;
            text.color = hole.IsActive ? activeColor : inactiveColor;
        }
    }
}
