using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace BilliardSling.Tests
{
    /// <summary>PlayerSpeedText shows the assigned body's speed with one decimal.</summary>
    public class PlayerSpeedTextTests
    {
        private GameObject bodyObject;
        private GameObject canvasObject;

        [TearDown]
        public void TearDown()
        {
            if (bodyObject != null) Object.Destroy(bodyObject);
            if (canvasObject != null) Object.Destroy(canvasObject);
        }

        [UnityTest]
        public IEnumerator ShowsBodySpeed()
        {
            bodyObject = new GameObject("SpeedTestBody");
            bodyObject.transform.position = new Vector2(1000f, 1000f);
            Rigidbody2D body = bodyObject.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;

            canvasObject = new GameObject("SpeedTestCanvas", typeof(Canvas));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var textObject = new GameObject("SpeedText", typeof(RectTransform));
            textObject.transform.SetParent(canvasObject.transform, false);
            Text text = textObject.AddComponent<Text>();
            textObject.SetActive(false);
            PlayerSpeedText speed = textObject.AddComponent<PlayerSpeedText>();
            typeof(PlayerSpeedText).GetField("body", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(speed, body);
            textObject.SetActive(true);

            body.linearVelocity = new Vector2(3f, 4f);
            yield return null;
            Assert.AreEqual("Speed: 5.0", text.text);

            body.linearVelocity = new Vector2(0f, -2.34f);
            yield return null;
            Assert.AreEqual("Speed: 2.3", text.text);

            body.linearVelocity = Vector2.zero;
            yield return null;
            Assert.AreEqual("Speed: 0.0", text.text);
        }
    }
}
