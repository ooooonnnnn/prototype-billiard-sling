using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace BilliardSling.Tests
{
    /// <summary>Loads the SceneMenu scene (first in the build list) and checks its button grid.</summary>
    public class SceneMenuTests
    {
        private SceneMenu menu;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 0.25f; // as if a level was left mid slow motion
            yield return SceneManager.LoadSceneAsync("SceneMenu", LoadSceneMode.Single);
            yield return null; // Start builds the grid
            menu = Object.FindAnyObjectByType<SceneMenu>();
            Assert.IsNotNull(menu);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
        }

        private static List<string> Labels(SceneMenu m)
        {
            var labels = new List<string>();
            foreach (var b in m.Buttons) labels.Add(b.GetComponentInChildren<Text>().text);
            return labels;
        }

        [UnityTest]
        public IEnumerator OneButtonPerSceneWithItsNameAndTimeScaleReset()
        {
            Assert.AreEqual(1f, Time.timeScale);
            CollectionAssert.AreEqual(new[] { "Level01", "BodySling" }, Labels(menu));
            var grid = menu.Buttons[0].transform.parent;
            Assert.IsNotNull(grid.GetComponent<GridLayoutGroup>());
            Assert.AreEqual(2, grid.childCount);
            yield break;
        }

        [UnityTest]
        public IEnumerator ClickingAButtonLoadsItsScene()
        {
            menu.Buttons[1].onClick.Invoke();
            for (int i = 0; i < 10 && SceneManager.GetActiveScene().name != "BodySling"; i++)
                yield return null;
            Assert.AreEqual("BodySling", SceneManager.GetActiveScene().name);
        }

        [UnityTest]
        public IEnumerator EmptyAndMissingEntriesAreSkipped()
        {
            menu.Scenes.Clear();
            menu.Scenes.Add(new SceneReference());
            menu.Scenes.Add(null);
            menu.Scenes.Add(new SceneReference("Assets/Scenes/DoesNotExist.unity"));
            menu.Scenes.Add(new SceneReference("Assets/Scenes/Level01.unity"));
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("DoesNotExist"));
            menu.Rebuild();
            yield return null; // old buttons destroyed
            CollectionAssert.AreEqual(new[] { "Level01" }, Labels(menu));
            Assert.AreEqual(1, menu.Buttons[0].transform.parent.childCount);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
