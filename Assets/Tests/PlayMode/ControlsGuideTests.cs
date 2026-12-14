using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BilliardSling.Tests
{
    public class ControlsGuideTests
    {
        private const string PrefabPath = "Assets/Prefabs/UI/ControlsGuide.prefab";

        private GameObject canvas;
        private ControlsGuide controls;
        private GameObject guide;
        private GameObject hint;

        [SetUp]
        public void SetUp()
        {
            canvas = new GameObject("TestCanvas", typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
#if UNITY_EDITOR
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
#else
            GameObject prefab = null;
            Assert.Ignore("Needs the Editor to load prefabs.");
#endif
            Assert.IsNotNull(prefab, PrefabPath);
            controls = Object.Instantiate(prefab, canvas.transform, false).GetComponent<ControlsGuide>();
            Assert.IsNotNull(controls);
            guide = controls.Guide;
            hint = controls.Hint;
            Assert.IsNotNull(guide);
            Assert.IsNotNull(hint);
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(canvas);
        }

        [UnityTest]
        public IEnumerator StartsWithGuideVisibleAndHintHidden()
        {
            yield return null;
            Assert.IsTrue(controls.IsVisible);
            Assert.IsTrue(guide.activeInHierarchy);
            Assert.IsFalse(hint.activeInHierarchy);
        }

        [UnityTest]
        public IEnumerator ToggleHidesGuideAndShowsHintThenRestores()
        {
            yield return null;
            controls.Toggle();
            yield return null;
            Assert.IsFalse(controls.IsVisible);
            Assert.IsFalse(guide.activeInHierarchy);
            Assert.IsTrue(hint.activeInHierarchy);

            controls.Toggle();
            yield return null;
            Assert.IsTrue(controls.IsVisible);
            Assert.IsTrue(guide.activeInHierarchy);
            Assert.IsFalse(hint.activeInHierarchy);
        }
    }
}
