using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace BilliardSling
{
    /// <summary>
    /// Esc loads the scene menu (the scene named <see cref="MenuSceneName"/>, "SceneMenu" by default).
    /// If that scene is not in the Build Settings list, a warning is logged and nothing is loaded.
    /// </summary>
    public class EscapeToMenu : MonoBehaviour
    {
        [Tooltip("Name of the scene to load on Esc (must be in the Build Settings list).")]
        [SerializeField] private string menuSceneName = "SceneMenu";

        /// <summary>
        /// Test seam: when set, called with the scene name instead of SceneManager.LoadScene
        /// (the Build Settings check is skipped too). Leave null in the game.
        /// </summary>
        public static Action<string> LoadSceneOverride;

        public string MenuSceneName { get => menuSceneName; set => menuSceneName = value; }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                LoadMenu();
        }

        /// <summary>Loads the menu scene (Esc calls this). Returns whether a load was requested.</summary>
        public bool LoadMenu()
        {
            if (LoadSceneOverride != null)
            {
                LoadSceneOverride(menuSceneName);
                return true;
            }
            if (string.IsNullOrEmpty(menuSceneName) || !Application.CanStreamedLevelBeLoaded(menuSceneName))
            {
                Debug.LogWarning($"EscapeToMenu: scene \"{menuSceneName}\" can't be loaded; add it to the Build Settings scene list.", this);
                return false;
            }
            SceneManager.LoadScene(menuSceneName, LoadSceneMode.Single);
            return true;
        }
    }
}
