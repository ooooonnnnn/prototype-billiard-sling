using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BilliardSling.Tests
{
    public class SlowMotionTests
    {
        private const float Factor = 0.25f;
        private const float SlowDuration = 1f;
        private const float FadeDuration = 1f;
        private const float Cooldown = 1f;
        private const float Margin = 0.2f; // real seconds of slack around each phase boundary

        private float originalTimeScale;
        private float originalFixedDeltaTime;
        private GameObject root;
        private GameObject indicator;
        private SlowMotionSettings settings;
        private SlowMotion slowMotion;

        [SetUp]
        public void SetUp()
        {
            originalTimeScale = Time.timeScale;
            originalFixedDeltaTime = Time.fixedDeltaTime;

            settings = ScriptableObject.CreateInstance<SlowMotionSettings>();
            settings.slowTimeScale = Factor;
            settings.slowDuration = SlowDuration;
            settings.fadeBackDuration = FadeDuration;
            settings.cooldown = Cooldown;

            root = new GameObject("TestSlowMotion");
            indicator = new GameObject("TestIndicator");
            slowMotion = root.AddComponent<SlowMotion>();
            slowMotion.Settings = settings;
            slowMotion.AvailableIndicator = indicator;
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(root);
            Object.Destroy(indicator);
            Object.Destroy(settings);
            Time.timeScale = originalTimeScale;
            Time.fixedDeltaTime = originalFixedDeltaTime;
        }

        private static IEnumerator WaitReal(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
        }

        [UnityTest]
        public IEnumerator FullCycle_SlowHoldFadeCooldownAvailable()
        {
            float baseFixed = Time.fixedDeltaTime;
            Assert.IsTrue(slowMotion.IsAvailable);
            Assert.IsTrue(indicator.activeSelf, "indicator hidden while available");

            Assert.IsTrue(slowMotion.TryActivate());
            Assert.AreEqual(Factor, Time.timeScale, 1e-6f, "time not slowed immediately");
            Assert.AreEqual(baseFixed * Factor, Time.fixedDeltaTime, 1e-7f, "fixedDeltaTime not scaled");
            Assert.AreEqual(SlowMotion.Phase.Slow, slowMotion.State);
            Assert.IsFalse(indicator.activeSelf, "indicator shown while active");

            // Holds for the slow duration.
            yield return WaitReal(SlowDuration - Margin);
            Assert.AreEqual(SlowMotion.Phase.Slow, slowMotion.State);
            Assert.AreEqual(Factor, Time.timeScale, 1e-6f, "time scale changed during the slow duration");

            // Fades back: halfway through the fade the scale is between factor and 1, rising.
            yield return WaitReal(Margin + FadeDuration * 0.5f);
            Assert.AreEqual(SlowMotion.Phase.FadingBack, slowMotion.State);
            float mid = Time.timeScale;
            float expectedMid = Mathf.Lerp(Factor, 1f, 0.5f);
            Assert.AreEqual(expectedMid, mid, 0.2f, "fade not linear over the fade duration");
            Assert.AreEqual(baseFixed * mid, Time.fixedDeltaTime, 1e-6f, "fixedDeltaTime not following the scale");
            Assert.IsFalse(indicator.activeSelf);
            yield return null;
            Assert.GreaterOrEqual(Time.timeScale, mid, "fade not monotonic");

            // Back to normal by the end of the fade, then cooldown.
            yield return WaitReal(FadeDuration * 0.5f + Margin);
            Assert.AreEqual(SlowMotion.Phase.Cooldown, slowMotion.State);
            Assert.AreEqual(1f, Time.timeScale, "time scale not restored exactly");
            Assert.AreEqual(baseFixed, Time.fixedDeltaTime, "fixedDeltaTime not restored exactly");
            Assert.IsFalse(indicator.activeSelf, "indicator shown during cooldown");

            // Cooldown expires: available again.
            yield return WaitReal(Cooldown);
            Assert.IsTrue(slowMotion.IsAvailable);
            Assert.IsTrue(indicator.activeSelf, "indicator not shown after cooldown");
        }

        [UnityTest]
        public IEnumerator ActivationIgnoredWhileActiveAndDuringCooldown_AllowedAfter()
        {
            Assert.IsTrue(slowMotion.TryActivate());
            yield return WaitReal(SlowDuration * 0.5f);
            Assert.IsFalse(slowMotion.TryActivate(), "re-activated while slow");
            Assert.AreEqual(SlowMotion.Phase.Slow, slowMotion.State);

            yield return WaitReal(SlowDuration * 0.5f + FadeDuration * 0.5f);
            Assert.AreEqual(SlowMotion.Phase.FadingBack, slowMotion.State);
            Assert.IsFalse(slowMotion.TryActivate(), "re-activated while fading back");

            yield return WaitReal(FadeDuration * 0.5f + Margin);
            Assert.AreEqual(SlowMotion.Phase.Cooldown, slowMotion.State);
            Assert.IsFalse(slowMotion.TryActivate(), "re-activated during cooldown");
            Assert.AreEqual(1f, Time.timeScale, "a blocked activation changed the time scale");

            yield return WaitReal(Cooldown + Margin);
            Assert.IsTrue(slowMotion.TryActivate(), "not available after the cooldown");
            Assert.AreEqual(Factor, Time.timeScale, 1e-6f);
        }

        [UnityTest]
        public IEnumerator DisableAndDestroyRestoreTime()
        {
            float baseFixed = Time.fixedDeltaTime;
            Assert.IsTrue(slowMotion.TryActivate());
            slowMotion.enabled = false;
            Assert.AreEqual(1f, Time.timeScale, "disable did not restore the time scale");
            Assert.AreEqual(baseFixed, Time.fixedDeltaTime, "disable did not restore fixedDeltaTime");
            yield return null;

            slowMotion.enabled = true;
            Assert.IsTrue(slowMotion.TryActivate());
            Object.Destroy(root);
            yield return null;
            Assert.AreEqual(1f, Time.timeScale, "destroy did not restore the time scale");
            Assert.AreEqual(baseFixed, Time.fixedDeltaTime, "destroy did not restore fixedDeltaTime");
        }
    }
}
