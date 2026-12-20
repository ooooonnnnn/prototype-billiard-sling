using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BilliardSling
{
    /// <summary>
    /// Scene selection menu: on start builds one button per scene in <see cref="Scenes"/> under
    /// <c>grid</c> (a GridLayoutGroup), labelled with the scene's name; clicking it loads the scene.
    /// Empty entries and scenes that aren't in the build list are skipped (the latter with a warning).
    /// Sets Time.timeScale to 1 on load (a level may be left mid slow motion).
    /// </summary>
    public class SceneMenu : MonoBehaviour
    {
        [Tooltip("Scenes to show, in grid order (left to right, top to bottom). Each must be in the build list.")]
        [SerializeField] private List<SceneReference> scenes = new List<SceneReference>();

        [Tooltip("Parent of the buttons; holds the GridLayoutGroup.")]
        [SerializeField] private RectTransform grid;

        [Tooltip("Button prefab: a Button with a legacy Text child for the label.")]
        [SerializeField] private Button buttonPrefab;

        private readonly List<Button> buttons = new List<Button>();

        public List<SceneReference> Scenes => scenes;

        /// <summary>The buttons built, in the order of their scenes.</summary>
        public IReadOnlyList<Button> Buttons => buttons;

        private void Awake()
        {
            Time.timeScale = 1f;
        }

        private void Start()
        {
            Rebuild();
        }

        /// <summary>Replaces the buttons with one per (loadable) entry of <see cref="Scenes"/>.</summary>
        public void Rebuild()
        {
            foreach (var b in buttons)
                if (b != null) Destroy(b.gameObject);
            buttons.Clear();

            foreach (var scene in scenes)
            {
                if (scene == null || scene.IsEmpty) continue;
                if (!scene.IsInBuild)
                {
                    Debug.LogWarning($"SceneMenu: '{scene.ScenePath}' isn't in the build list; no button for it.", this);
                    continue;
                }

                var button = Instantiate(buttonPrefab, grid, false);
                button.name = scene.SceneName;
                var label = button.GetComponentInChildren<Text>();
                if (label != null) label.text = scene.SceneName;
                string path = scene.ScenePath;
                button.onClick.AddListener(() => SceneManager.LoadScene(path));
                buttons.Add(button);
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            var inBuild = new HashSet<string>();
            foreach (var s in UnityEditor.EditorBuildSettings.scenes)
                if (s.enabled) inBuild.Add(s.path);
            foreach (var scene in scenes)
                if (scene != null && !scene.IsEmpty && !inBuild.Contains(scene.ScenePath))
                    Debug.LogWarning($"SceneMenu: '{scene.ScenePath}' isn't in the build list (File > Build Profiles).", this);
        }
#endif
    }
}
