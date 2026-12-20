using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace BilliardSling.Tests
{
    /// <summary>EscapeToMenu in BaseLevelObjects: the prefab has it, it requests the menu scene, and the
    /// levels' BaseLevelObjects instances still have their references.</summary>
    public class EscapeToMenuTests
    {
        private const string PrefabPath = "Assets/Prefabs/BaseLevelObjects.prefab";

        private GameObject instance;

        [TearDown]
        public void TearDown()
        {
            EscapeToMenu.LoadSceneOverride = null;
            if (instance != null)
                Object.Destroy(instance);
        }

        private static GameObject LoadPrefab()
        {
#if UNITY_EDITOR
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
#else
            GameObject prefab = null;
            Assert.Ignore("Needs the Editor to load prefabs.");
#endif
            Assert.IsNotNull(prefab, PrefabPath);
            return prefab;
        }

        [Test]
        public void PrefabHasEscapeToMenuChildWithDefaultSceneName()
        {
            Transform child = LoadPrefab().transform.Find("EscapeToMenu");
            Assert.IsNotNull(child, "EscapeToMenu child missing");
            var esc = child.GetComponent<EscapeToMenu>();
            Assert.IsNotNull(esc, "EscapeToMenu component missing");
            Assert.AreEqual("SceneMenu", esc.MenuSceneName);
            Assert.IsNull(child.GetComponent<Canvas>(), "should not be a UI object");
        }

        [UnityTest]
        public IEnumerator LoadMenuRequestsSceneMenu()
        {
            instance = Object.Instantiate(LoadPrefab(), new Vector3(1000f, 1000f, 0f), Quaternion.identity);
            yield return null;
            var requested = new List<string>();
            EscapeToMenu.LoadSceneOverride = requested.Add;

            Assert.IsTrue(instance.GetComponentInChildren<EscapeToMenu>().LoadMenu());
            CollectionAssert.AreEqual(new[] { "SceneMenu" }, requested);
        }

        [UnityTest]
        public IEnumerator UnloadableSceneLogsWarningInsteadOfThrowing()
        {
            var go = new GameObject("EscTest");
            instance = go;
            var esc = go.AddComponent<EscapeToMenu>();
            esc.MenuSceneName = "NoSuchScene_EscapeToMenuTest";
            yield return null;

            LogAssert.Expect(LogType.Warning, new Regex("NoSuchScene_EscapeToMenuTest"));
            Assert.IsFalse(esc.LoadMenu());
            yield return null;
            Assert.AreEqual(SceneManager.GetActiveScene().name, go.scene.name, "scene must not change");
        }

        [UnityTest]
        public IEnumerator Level01KeepsBaseLevelObjectsReferences()
        {
            yield return CheckScene("Level01");
        }

        [UnityTest]
        public IEnumerator BodySlingKeepsBaseLevelObjectsReferences()
        {
            yield return CheckScene("BodySling");
        }

        private static IEnumerator CheckScene(string scene)
        {
            yield return SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            var root = GameObject.Find("BaseLevelObjects");
            Assert.IsNotNull(root, scene + ": BaseLevelObjects missing");

            Assert.IsNotNull(root.GetComponentInChildren<EscapeToMenu>(true), scene + ": EscapeToMenu missing");

            var keeper = root.GetComponentInChildren<ScoreKeeper>(true);
            Assert.IsNotNull(keeper, scene + ": ScoreKeeper missing");
            var scoreText = typeof(ScoreKeeper).GetField("scoreText",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(keeper) as Text;
            Assert.IsNotNull(scoreText, scene + ": ScoreKeeper text missing");
            Assert.AreSame(root.transform.Find("ScoreHUD/ScoreText").gameObject, scoreText.gameObject, scene + ": ScoreKeeper text");

            var indicator = root.transform.Find("SlowMotionCanvas/SlowMoAvailableText");
            Assert.IsNotNull(indicator, scene + ": slow-mo indicator missing");
            var slowMotion = Object.FindAnyObjectByType<SlowMotion>(FindObjectsInactive.Include);
            if (slowMotion != null)
                Assert.AreSame(indicator.gameObject, slowMotion.AvailableIndicator, scene + ": SlowMotion indicator");

            var guide = root.GetComponentInChildren<ControlsGuide>(true);
            Assert.IsNotNull(guide, scene + ": ControlsGuide missing");
            Assert.IsNotNull(guide.Guide, scene + ": guide text missing");
            Assert.IsNotNull(guide.Hint, scene + ": hint missing");
            StringAssert.Contains("Esc: scene menu", guide.Guide.GetComponent<Text>().text, scene + ": guide text");
        }
    }
}
