using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BilliardSling.Tests
{
    /// <summary>
    /// Instant grab: Press(aim, target) with a grabbable target in reach attaches at once (through
    /// obstacles); only the visual tip travels. Anything else behaves as the plain tip shot.
    /// Objects are built far from the origin; any enemy or grabbable left in the scene by other tests
    /// is deactivated for the test and reactivated afterwards (so auto-aim sees only the test's objects).
    /// </summary>
    public class TetherInstantGrabTests
    {
        private const float Tolerance = 1e-3f;
        private static readonly Vector2 Origin = new Vector2(1000f, 1000f);

        private readonly List<GameObject> created = new List<GameObject>();
        private readonly List<GameObject> hidden = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            foreach (MonoBehaviour behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude))
            {
                if ((behaviour is Enemy || behaviour is IGrabbable) && behaviour.gameObject.activeSelf)
                {
                    behaviour.gameObject.SetActive(false);
                    hidden.Add(behaviour.gameObject);
                }
            }
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in created)
                if (go != null)
                    Object.Destroy(go);
            created.Clear();
            foreach (GameObject go in hidden)
                if (go != null)
                    go.SetActive(true);
            hidden.Clear();
        }

        // ---------- helpers ----------

        private GameObject Track(GameObject go)
        {
            created.Add(go);
            return go;
        }

        private Tether CreatePlayer()
        {
            var player = Track(new GameObject("TestPlayer"));
            player.transform.position = Origin;
            var body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            player.AddComponent<CircleCollider2D>().radius = 0.5f;
            return player.AddComponent<Tether>();
        }

        private TestGrabbable CreateGrabbable(Vector2 position, bool canBeGrabbed = true)
        {
            var go = Track(new GameObject("TestGrabbable"));
            go.transform.position = Origin + position;
            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            go.AddComponent<CircleCollider2D>().radius = 0.5f;
            var grabbable = go.AddComponent<TestGrabbable>();
            grabbable.canBeGrabbed = canBeGrabbed;
            return grabbable;
        }

        private void CreateWall(Vector2 center, Vector2 size)
        {
            var go = Track(new GameObject("TestWall"));
            go.transform.position = Origin + center;
            go.AddComponent<BoxCollider2D>().size = size;
        }

        private static Vector2 Centre(TestGrabbable g) => g.Body.position;

        // ---------- instant grab ----------

        [UnityTest]
        public IEnumerator InRangeTargetAttachesOnPressThroughObstacle()
        {
            Tether tether = CreatePlayer();
            TestGrabbable target = CreateGrabbable(new Vector2(4f, 0f));
            CreateWall(new Vector2(2f, 0f), new Vector2(0.2f, 3f)); // between player and target
            Assert.LessOrEqual(4f, tether.MaxDistance, "test premise: target in reach");
            Assert.GreaterOrEqual(tether.RopeLength, 4f, "test premise: slack rope, body stays put");
            yield return new WaitForFixedUpdate();

            tether.Press(Centre(target), target);

            Assert.AreEqual(Tether.TetherState.Attached, tether.State, "did not attach on press");
            Assert.IsNotNull(tether.Joint, "no joint on press");
            Assert.AreSame(target.Body, tether.Joint.connectedBody);
            Assert.AreEqual(tether.RopeLength, tether.Joint.distance, Tolerance);
            Assert.AreSame(target, tether.Grabbed);
            Assert.AreEqual(1, target.GrabbedCount, "OnGrabbed not called once");
            Assert.IsTrue(tether.VisualTipTravelling, "visual tip not travelling");
            Assert.AreEqual(0f, (tether.TipPosition - Origin).magnitude, Tolerance, "visual tip not starting at the player");

            // The visual tip advances at tipSpeed toward the body (no hit on the wall) and reaches it.
            float stepLength = tether.TipSpeed * Time.fixedDeltaTime;
            int expectedSteps = Mathf.CeilToInt(4f / stepLength);
            int steps = 0;
            while (tether.VisualTipTravelling && steps < expectedSteps + 5)
            {
                yield return new WaitForFixedUpdate();
                steps++;
                Vector2 player = tether.GetComponent<Rigidbody2D>().position;
                float expected = Mathf.Min(steps * stepLength, (Centre(target) - player).magnitude);
                Assert.AreEqual(expected, (tether.TipPosition - player).magnitude, 0.01f, $"tip not at tipSpeed (step {steps})");
            }

            Assert.IsFalse(tether.VisualTipTravelling, "visual tip never reached the body");
            Assert.LessOrEqual(steps, expectedSteps + 1, "visual tip slower than tipSpeed");
            Assert.AreEqual(0f, (tether.TipPosition - Centre(target)).magnitude, Tolerance, "tip not on the body");
            Assert.AreEqual(Tether.TetherState.Attached, tether.State, "lost the grab");
            Assert.AreEqual(1, target.GrabbedCount);

            tether.Release();
            Assert.AreEqual(Tether.TetherState.Idle, tether.State);
            Assert.AreEqual(1, target.ReleasedCount);
        }

        [UnityTest]
        public IEnumerator VisualTipFollowsMovingBody()
        {
            Tether tether = CreatePlayer();
            TestGrabbable target = CreateGrabbable(new Vector2(4f, 0f));
            yield return new WaitForFixedUpdate();

            tether.Press(Centre(target), target);
            target.Body.linearVelocity = new Vector2(0f, 5f);
            for (int i = 0; i < 50 && tether.VisualTipTravelling; i++)
                yield return new WaitForFixedUpdate();

            Assert.IsFalse(tether.VisualTipTravelling, "visual tip never reached the moving body");
            Assert.Greater(Centre(target).y - Origin.y, 0.1f, "test premise: body moved");
            // The tip reaches the body's centre in FixedUpdate; the physics step after it moves the body one more step.
            Assert.AreEqual(0f, (tether.TipPosition - Centre(target)).magnitude, 5f * Time.fixedDeltaTime + 0.01f, "tip not on the moved body");
            tether.Release();
        }

        [UnityTest]
        public IEnumerator ReleaseDuringVisualTravelThrows()
        {
            Tether tether = CreatePlayer();
            TestGrabbable target = CreateGrabbable(new Vector2(4f, 0f));
            yield return new WaitForFixedUpdate();

            tether.Press(Centre(target), target);
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(tether.VisualTipTravelling, "test premise: tip still travelling");

            target.Body.linearVelocity = new Vector2(1f, 0f);
            tether.Release();

            Assert.AreEqual(Tether.TetherState.Idle, tether.State, "did not throw");
            Assert.IsNull(tether.Joint, "joint not removed");
            Assert.IsNull(tether.Grabbed);
            Assert.IsFalse(tether.VisualTipTravelling);
            Assert.AreEqual(1, target.ReleasedCount, "OnReleased not called once");
            yield return new WaitForFixedUpdate();
            Assert.IsNull(tether.GetComponent<DistanceJoint2D>(), "joint component left behind");
            Assert.AreEqual(1f, target.Body.linearVelocity.x, 0.05f, "thrown body lost its velocity");
        }

        [UnityTest]
        public IEnumerator OutOfRangeTargetShootsTipAsBefore()
        {
            Tether tether = CreatePlayer();
            TestGrabbable target = CreateGrabbable(new Vector2(8f, 0f));
            Assert.Greater(8f - 0.5f, tether.MaxDistance, "test premise: target (and its collider) out of reach");
            yield return new WaitForFixedUpdate();

            tether.Press(Centre(target), target);
            Assert.AreEqual(Tether.TetherState.Extending, tether.State, "out-of-range target grabbed instantly");
            Assert.IsFalse(tether.VisualTipTravelling);

            float farthest = 0f;
            for (int i = 0; i < 50 && tether.State == Tether.TetherState.Extending; i++)
            {
                yield return new WaitForFixedUpdate();
                farthest = Mathf.Max(farthest, (tether.TipPosition - Origin).magnitude);
            }
            Assert.AreEqual(Tether.TetherState.Retracting, tether.State, "did not reel back");
            Assert.AreEqual(tether.MaxDistance, farthest, Tolerance, "did not stop at max distance");
            Assert.AreEqual(0, target.GrabbedCount);
        }

        [UnityTest]
        public IEnumerator UngrabbableTargetInRangeShootsTipAsBefore()
        {
            Tether tether = CreatePlayer();
            TestGrabbable target = CreateGrabbable(new Vector2(3f, 0f), canBeGrabbed: false);
            yield return new WaitForFixedUpdate();

            tether.Press(Centre(target), target);
            Assert.AreEqual(Tether.TetherState.Extending, tether.State, "ungrabbable target grabbed instantly");

            for (int i = 0; i < 50 && tether.State == Tether.TetherState.Extending; i++)
                yield return new WaitForFixedUpdate();
            Assert.AreEqual(Tether.TetherState.Retracting, tether.State, "did not reel back off the target");
            Assert.AreEqual(2.5f, (tether.TipPosition - Origin).x, Tolerance, "tip did not stop on the target's surface");
            Assert.AreEqual(0, target.GrabbedCount);
        }

        // ---------- through auto-aim ----------

        [UnityTest]
        public IEnumerator AutoAimInRangeTargetIsGrabbedInstantlyThroughObstacle()
        {
            Tether tether = CreatePlayer();
            TetherAutoAim aim = tether.gameObject.AddComponent<TetherAutoAim>();
            TestGrabbable near = CreateGrabbable(new Vector2(0f, 3f));
            CreateGrabbable(new Vector2(-4.5f, 0f));
            CreateWall(new Vector2(0f, 1.5f), new Vector2(3f, 0.2f)); // between player and target
            yield return new WaitForFixedUpdate();

            Assert.IsTrue(aim.TryGetAimTarget(out Vector2 point, out IGrabbable target), "no target chosen");
            Assert.AreSame(near, target, "wrong target exposed");
            Assert.AreEqual(0f, (point - Centre(near)).magnitude, Tolerance);

            tether.Press(point, target);
            Assert.AreEqual(Tether.TetherState.Attached, tether.State, "did not attach on press");
            Assert.AreSame(near, tether.Grabbed);
            tether.Release();
        }

        [UnityTest]
        public IEnumerator AutoAimCursorFallbackHasNoTargetAndShootsTip()
        {
            Tether tether = CreatePlayer();
            TetherAutoAim aim = tether.gameObject.AddComponent<TetherAutoAim>();
            Vector2 cursor = Origin + new Vector2(-3f, 2f);
            aim.SetCursorOverride(cursor);
            yield return new WaitForFixedUpdate();

            Assert.IsTrue(aim.TryGetAimTarget(out Vector2 point, out IGrabbable target));
            Assert.IsNull(target, "cursor aim exposed a target");
            Assert.AreEqual(0f, (point - cursor).magnitude, Tolerance);

            tether.Press(point, target);
            Assert.AreEqual(Tether.TetherState.Extending, tether.State, "tether did not fire the tip");
            yield return new WaitForFixedUpdate();
            Vector2 tipDirection = (tether.TipPosition - Origin).normalized;
            Assert.Greater(Vector2.Dot(tipDirection, (cursor - Origin).normalized), 0.999f, "tip not heading to the cursor");
            tether.Release();
            Assert.AreEqual(Tether.TetherState.Retracting, tether.State);
        }
    }
}
