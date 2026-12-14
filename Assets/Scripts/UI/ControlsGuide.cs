using UnityEngine;
using UnityEngine.InputSystem;

namespace BilliardSling
{
    /// <summary>
    /// Controls guide: Tab toggles the guide object; it starts visible. While the guide is hidden the hint
    /// object ("Tab: show controls") is shown instead.
    /// </summary>
    public class ControlsGuide : MonoBehaviour
    {
        [Tooltip("The controls list, shown while the guide is visible.")]
        [SerializeField] private GameObject guide;
        [Tooltip("Shown only while the guide is hidden (\"Tab: show controls\").")]
        [SerializeField] private GameObject hint;

        public bool IsVisible { get; private set; } = true;

        public GameObject Guide { get => guide; set { guide = value; Apply(); } }
        public GameObject Hint { get => hint; set { hint = value; Apply(); } }

        private void Awake()
        {
            Apply();
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.tabKey.wasPressedThisFrame)
                Toggle();
        }

        public void Toggle()
        {
            SetVisible(!IsVisible);
        }

        public void SetVisible(bool visible)
        {
            IsVisible = visible;
            Apply();
        }

        private void Apply()
        {
            if (guide != null)
                guide.SetActive(IsVisible);
            if (hint != null)
                hint.SetActive(!IsVisible);
        }
    }
}
