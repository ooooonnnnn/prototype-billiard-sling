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
            CollectionAssert.AreEqual(new[] { "BullseyeFunnel", "GlueSquare", "PayoffCorners" }, Labels(menu));
            var grid = menu.Buttons[0].transform.parent;
            Assert.IsNotNull(grid.GetComponent<GridLayoutGroup>());
            Assert.AreEqual(3, grid.childCount);
            yield break;
        }

        [UnityTest]
        public IEnumerator EachButtonLoadsItsSceneAndEscapeReturnsToTheMenu()
        {
            string[] names = { "BullseyeFunnel", "GlueSquare", "PayoffCorners" };
            for (int b = 0; b < names.Length; b++)
            {
                menu.Buttons[b].onClick.Invoke();
                for (int i = 0; i < 10 && SceneManager.GetActiveScene().name != names[b]; i++)
                    yield return null;
                Assert.AreEqual(names[b], SceneManager.GetActiveScene().name);

                var escape = Object.FindAnyObjectByType<EscapeToMenu>();
                Assert.IsNotNull(escape, names[b] + " has no EscapeToMenu");
                Assert.IsTrue(escape.LoadMenu());
                for (int i = 0; i < 10 && SceneManager.GetActiveScene().name != "SceneMenu"; i++)
                    yield return null;
                Assert.AreEqual("SceneMenu", SceneManager.GetActiveScene().name);
                yield return null; // Start builds the grid
                menu = Object.FindAnyObjectByType<SceneMenu>();
            }
        }

        [UnityTest]
        public IEnumerator EmptyAndMissingEntriesAreSkipped()
        {
            menu.Scenes.Clear();
            menu.Scenes.Add(new SceneReference());
            menu.Scenes.Add(null);
            menu.Scenes.Add(new SceneReference("Assets/Scenes/DoesNotExist.unity"));
            menu.Scenes.Add(new SceneReference("Assets/Scenes/BodySling.unity"));
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("DoesNotExist"));
            menu.Rebuild();
            yield return null; // old buttons destroyed
            CollectionAssert.AreEqual(new[] { "BodySling" }, Labels(menu));
            Assert.AreEqual(1, menu.Buttons[0].transform.parent.childCount);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
