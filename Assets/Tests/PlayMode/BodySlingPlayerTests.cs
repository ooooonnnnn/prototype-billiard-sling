using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BilliardSling.Tests
{
    /// <summary>The body-sling player with its default values, far from the origin, driven without a mouse.</summary>
    public class BodySlingPlayerTests
    {
        private const float MaxDrag = 2.4107f;
        private static readonly Vector2 Origin = new Vector2(1000f, 1000f);

        private readonly List<GameObject> created = new List<GameObject>();
        private BodySlingPlayer player;
        private Rigidbody2D body;
        private int flightsStarted;

        private class TargetDouble : MonoBehaviour, IBodySlingTarget
        {
            public bool Alive = true;
            public int Hits;
            public Vector2 Direction;
            public float LaunchSpeed;
            public float Damage;

            public Vector2 Position => transform.position;
            public float Radius => 0.5f;
            public bool CanBeHit => Alive;

            public void HitByBody(Vector2 direction, float launchSpeed, float damage)
            {
                Hits++;
                Direction = direction;
                LaunchSpeed = launchSpeed;
                Damage = damage;
            }
        }

        [SetUp]
        public void SetUp()
        {
            flightsStarted = 0;
            BodySlingEvents.FlightStarted += CountFlight;

            var go = new GameObject("TestBodySlingPlayer");
            created.Add(go);
            go.transform.position = Origin;
            body = go.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            go.AddComponent<CircleCollider2D>().radius = 0.5f;
            player = go.AddComponent<BodySlingPlayer>();
            player.SetCursorOverride(Origin);
        }

        [TearDown]
        public void TearDown()
        {
            BodySlingEvents.FlightStarted -= CountFlight;
            foreach (GameObject go in created)
                Object.Destroy(go);
            created.Clear();
        }

        private void CountFlight() => flightsStarted++;

        private void CreateWall(Vector2 centre, Vector2 size)
        {
            var wall = new GameObject("TestWall") { layer = LayerMask.NameToLayer("Obstacle") };
            created.Add(wall);
            wall.transform.position = centre;
            wall.AddComponent<BoxCollider2D>().size = size;
            Physics2D.SyncTransforms();
        }

        private TargetDouble CreateTarget(Vector2 position)
        {
            var go = new GameObject("TestTarget") { layer = LayerMask.NameToLayer("Enemy") };
            created.Add(go);
            go.transform.position = position;
            go.AddComponent<CircleCollider2D>().radius = 0.5f;
            Physics2D.SyncTransforms();
            return go.AddComponent<TargetDouble>();
        }

        /// <summary>Presses, pulls back by <paramref name="pull"/> and waits until the body has followed.</summary>
        private IEnumerator PullBack(Vector2 pull)
        {
            player.Press();
            Assert.IsTrue(player.IsDragging);
            player.SetCursorOverride(Origin + pull);
            yield return null;
            yield return null;
        }

        private IEnumerator WaitForLanding()
        {
            while (player.IsInFlight)
            {
                player.SetCursorOverride(player.Position); // no walking after the landing
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator DragClampsAtMaxAndFollowsTheCursorOffset()
        {
            yield return PullBack(new Vector2(-1f, 0.5f));
            Assert.Less(Vector2.Distance(player.Position, Origin + new Vector2(-1f, 0.5f)), 1e-3f);

            player.SetCursorOverride(Origin + new Vector2(-10f, 0f));
            yield return null;
            yield return null;
            Assert.AreEqual(MaxDrag, Vector2.Distance(player.Position, Origin), 1e-3f);
            Assert.AreEqual(1f, player.Power, 1e-3f);
        }

        [UnityTest]
        public IEnumerator WallBlocksDragAndLimitsPowerWhilePlayerSlides()
        {
            // Thin wall whose near face is 1.5 to the left: the body can move 1.0.
            CreateWall(Origin + new Vector2(-1.55f, 0f), new Vector2(0.1f, 10f));
            yield return PullBack(new Vector2(-10f, 0f));
            Assert.AreEqual(1f, Origin.x - player.Position.x, 0.02f);
            Assert.AreEqual(1f / MaxDrag, player.Power, 0.01f);

            player.SetCursorOverride(Origin + new Vector2(-1.6f, 1.6f));
            yield return null;
            yield return null;
            Assert.AreEqual(1f, Origin.x - player.Position.x, 0.02f, "left the wall");
            Assert.AreEqual(1.6f, player.Position.y - Origin.y, 0.02f, "did not slide");
        }

        [UnityTest]
        public IEnumerator ShortDragCancels()
        {
            yield return PullBack(new Vector2(-0.3f, 0f));
            player.Release();
            Assert.IsFalse(player.IsInFlight);
            Assert.IsFalse(player.IsDragging);
            Assert.AreEqual(0, flightsStarted);
        }

        // Drag, and the travel and time measured in the HTML build.
        [UnityTest]
        public IEnumerator LaunchMatchesReference(
            [ValueSource(nameof(ReferenceLaunches))] Vector3 launch)
        {
            Vector2 pull = new Vector2(-3f, -4f) / 5f * launch.x;
            yield return PullBack(pull);
            Vector2 start = player.Position;

            player.Release();
            float startTime = Time.time;
            Assert.IsTrue(player.IsInFlight);
            Assert.AreEqual(1, flightsStarted);
            yield return null;
            Assert.Greater(Vector2.Distance(player.Position, start), 0f, "did not move in the first frame");
            Assert.Greater(body.linearVelocity.magnitude, 0f);

            while (player.IsInFlight)
            {
                player.SetCursorOverride(player.Position);
                player.Press(); // ignored in flight
                Assert.IsFalse(player.IsDragging);
                yield return null;
            }

            float duration = Time.time - startTime;
            Vector2 travel = player.Position - start;
            Debug.Log($"Body sling drag {launch.x}: travel {travel.magnitude:0.000} (reference {launch.y}), " +
                      $"time {duration:0.000} (reference {launch.z})");
            Assert.Less(Vector2.Angle(travel, -pull), 0.1f);
            Assert.AreEqual(launch.y, travel.magnitude, launch.y * 0.05f);
            Assert.AreEqual(launch.z, duration, launch.z * 0.05f + Time.deltaTime);
        }

        private static readonly Vector3[] ReferenceLaunches =
        {
            new Vector3(0.3215f, 2.6f, 0.40f),
            new Vector3(1.07f, 3.75f, 0.43f),
            new Vector3(MaxDrag, 6f, 0.45f),
        };

        [UnityTest]
        public IEnumerator FlightHitsEachTargetOnceAndPassesThrough()
        {
            TargetDouble near = CreateTarget(Origin + new Vector2(1f, 0.9f));
            TargetDouble far = CreateTarget(Origin + new Vector2(2f, -0.5f));
            TargetDouble outside = CreateTarget(Origin + new Vector2(1f, -1.2f));
            TargetDouble dead = CreateTarget(Origin + new Vector2(1.5f, 0f));
            dead.Alive = false;

            yield return PullBack(new Vector2(-MaxDrag * 0.44f, 0f));
            player.Release();
            yield return WaitForLanding();

            foreach (TargetDouble hit in new[] { near, far })
            {
                Assert.AreEqual(1, hit.Hits);
                Assert.Less(Vector2.Angle(hit.Direction, Vector2.right), 0.1f);
                Assert.AreEqual(19.286f + 24.286f * 0.44f, hit.LaunchSpeed, 0.05f);
                Assert.AreEqual(16f, hit.Damage); // round(7 + 21 * 0.44)
            }
            Assert.AreEqual(0, outside.Hits);
            Assert.AreEqual(0, dead.Hits);
            Assert.Greater(player.Position.x, Origin.x + 2.5f, "did not pass through");
        }

        [UnityTest]
        public IEnumerator WallEndsFlightWithoutTunnelling()
        {
            // 0.05 thick, touched after about 2.4 units at close to full speed.
            CreateWall(Origin + new Vector2(0.525f, 0f), new Vector2(0.05f, 10f));
            TargetDouble behind = CreateTarget(Origin + new Vector2(1.2f, 0f));
            yield return PullBack(new Vector2(-MaxDrag, 0f));
            player.Release();
            float startTime = Time.time;
            yield return WaitForLanding();

            Assert.Less(Time.time - startTime, 0.2f + Time.deltaTime, "the wall did not end the flight");
            Assert.AreEqual(Origin.x, player.Position.x, 0.02f);
            Assert.AreEqual(0f, body.linearVelocity.magnitude, 1e-3f);
            Assert.AreEqual(0, behind.Hits);
        }

        [UnityTest]
        public IEnumerator WalksAtTopSpeedAndStopsNearTheCursor()
        {
            Vector2 cursor = Origin + new Vector2(8f, 0f);
            player.SetCursorOverride(cursor);
            float startTime = Time.time;
            float peak = 0f;
            while (player.Position.x < Origin.x + 7.14f && Time.time - startTime < 3f)
            {
                yield return null;
                peak = Mathf.Max(peak, body.linearVelocity.magnitude);
            }
            float duration = Time.time - startTime;
            Debug.Log($"Body sling walk: 7.14 units in {duration:0.000} s, top speed {peak:0.000}");
            Assert.AreEqual(8.571f, peak, 0.01f);

            float end = Time.time + 1.5f;
            while (Time.time < end)
                yield return null;
            Assert.AreEqual(0.4286f, cursor.x - player.Position.x, 0.05f);
            Assert.Less(body.linearVelocity.magnitude, 0.05f);
        }

        [UnityTest]
        public IEnumerator WalkingSlidesAlongWallsIntoACorner()
        {
            CreateWall(Origin + new Vector2(2f, 0f), new Vector2(1f, 10f));
            CreateWall(Origin + new Vector2(0f, 3f), new Vector2(10f, 1f));
            player.SetCursorOverride(Origin + new Vector2(6f, 5f));
            float end = Time.time + 1.5f;
            while (Time.time < end)
                yield return null;
            Assert.Less(Vector2.Distance(player.Position, Origin + new Vector2(1f, 2f)), 0.05f);

            player.SetCursorOverride(Origin);
            end = Time.time + 1f;
            while (Time.time < end)
                yield return null;
            Assert.Less(Vector2.Distance(player.Position, Origin), 0.5f, "stuck in the corner");
        }
    }
}
