using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BilliardSling.Tests
{
    public class TetherTests
    {
        private const float Tolerance = 1e-3f;

        // Everything is built far away from any scene content other tests may leave loaded (Level01).
        private static readonly Vector2 Origin = new Vector2(1000f, 1000f);
        private readonly List<GameObject> created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in created)
                if (go != null)
                    Object.Destroy(go);
            created.Clear();
        }

        // ---------- helpers ----------

        private GameObject Track(GameObject go)
        {
            created.Add(go);
            return go;
        }

        private Tether CreatePlayer(Vector2 position)
        {
            var player = Track(new GameObject("TestPlayer"));
            player.transform.position = Origin + position;
            var body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.freezeRotation = true;
            player.AddComponent<CircleCollider2D>().radius = 0.5f;
            return player.AddComponent<Tether>();
        }

        /// <summary>Sets the tether's serialized rope length (private field, no runtime setter).</summary>
        private static void SetRopeLength(Tether tether, float ropeLength)
        {
            FieldInfo field = typeof(Tether).GetField("ropeLength", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(field, "Tether.ropeLength field not found");
            field.SetValue(tether, ropeLength);
            Assert.AreEqual(ropeLength, tether.RopeLength, Tolerance);
        }

        private Rigidbody2D CreateBody(string name, Vector2 position, float mass = 1f)
        {
            var go = Track(new GameObject(name));
            go.transform.position = Origin + position;
            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.mass = mass;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.freezeRotation = true;
            go.AddComponent<CircleCollider2D>().radius = 0.5f;
            return body;
        }

        private TestGrabbable CreateGrabbable(Vector2 position, bool canBeGrabbed = true, float mass = 1f)
        {
            var grabbable = CreateBody("TestGrabbable", position, mass).gameObject.AddComponent<TestGrabbable>();
            grabbable.canBeGrabbed = canBeGrabbed;
            return grabbable;
        }

        /// <summary>Static box collider (no rigidbody). Positions are relative to <see cref="Origin"/>.</summary>
        private GameObject CreateWall(Vector2 center, Vector2 size)
        {
            var go = Track(new GameObject("TestWall"));
            go.transform.position = Origin + center;
            go.AddComponent<BoxCollider2D>().size = size;
            return go;
        }

        private TestDamageable CreateDamageable(Vector2 center, Vector2 size) =>
            CreateWall(center, size).AddComponent<TestDamageable>();

        private static IEnumerator Steps(int count)
        {
            for (int i = 0; i < count; i++)
                yield return new WaitForFixedUpdate();
        }

        private static IEnumerator WaitForState(Tether tether, Tether.TetherState state, int maxSteps)
        {
            for (int i = 0; i < maxSteps && tether.State != state; i++)
                yield return new WaitForFixedUpdate();
        }

        private IEnumerator ShootAndAttach(Tether tether, TestGrabbable target)
        {
            yield return new WaitForFixedUpdate();
            tether.Press(target.transform.position);
            yield return WaitForState(tether, Tether.TetherState.Attached, 50);
            Assert.AreEqual(Tether.TetherState.Attached, tether.State, "did not attach");
        }

        // ---------- shooting / reeling ----------

        [UnityTest]
        public IEnumerator TipRetractsAtMaxDistance()
        {
            Tether tether = CreatePlayer(Vector2.zero);
            SetRopeLength(tether, 2f); // the rope length must not limit the reach
            Assert.AreNotEqual(tether.RopeLength, tether.MaxDistance, "test premise");
            yield return new WaitForFixedUpdate();

            tether.Press(Origin + new Vector2(10f, 0f));
            Assert.AreEqual(Tether.TetherState.Extending, tether.State);

            float stepLength = tether.TipSpeed * Time.fixedDeltaTime;
            int expectedSteps = Mathf.CeilToInt(tether.MaxDistance / stepLength);
            float farthest = 0f;
            int steps = 0;
            while (tether.State == Tether.TetherState.Extending && steps < expectedSteps + 5)
            {
                yield return new WaitForFixedUpdate();
                steps++;
                farthest = Mathf.Max(farthest, (tether.TipPosition - Origin).magnitude);
            }

            Assert.AreEqual(Tether.TetherState.Retracting, tether.State, "did not start reeling back");
            Assert.LessOrEqual(steps, expectedSteps + 1, "tip slower than tipSpeed");
            Assert.AreEqual(tether.MaxDistance, farthest, Tolerance, "did not stop exactly at max distance");
            Assert.AreEqual(0f, (tether.TipPosition - Origin).y, Tolerance, "tip left the aim line");

            int reelSteps = Mathf.CeilToInt(tether.MaxDistance / (tether.ReelSpeed * Time.fixedDeltaTime));
            yield return WaitForState(tether, Tether.TetherState.Idle, reelSteps + 2);
            Assert.AreEqual(Tether.TetherState.Idle, tether.State, "tip did not return");
        }

        [UnityTest]
        public IEnumerator ReleasingButtonReelsBack()
        {
            Tether tether = CreatePlayer(Vector2.zero);
            yield return new WaitForFixedUpdate();

            tether.Press(Origin + new Vector2(0f, 10f));
            yield return Steps(3);
            Assert.AreEqual(Tether.TetherState.Extending, tether.State);

            tether.Release();
            Assert.AreEqual(Tether.TetherState.Retracting, tether.State);
            yield return WaitForState(tether, Tether.TetherState.Idle, 20);
            Assert.AreEqual(Tether.TetherState.Idle, tether.State);
        }

        [UnityTest]
        public IEnumerator TipRetractsOnHittingThinObstacleWithoutTunneling()
        {
            Tether tether = CreatePlayer(Vector2.zero);
            // Much thinner than one step of the tip (tipSpeed * dt = 0.5 by default).
            const float wallX = 2.03f, wallWidth = 0.05f;
            CreateWall(new Vector2(wallX, 0f), new Vector2(wallWidth, 2f));
            Assert.Greater(tether.TipSpeed * Time.fixedDeltaTime, wallWidth * 2f, "test premise: wall thinner than a step");

            yield return new WaitForFixedUpdate();
            tether.Press(Origin + new Vector2(10f, 0f));
            yield return WaitForState(tether, Tether.TetherState.Retracting, 50);

            Assert.AreEqual(Tether.TetherState.Retracting, tether.State);
            Assert.AreEqual(wallX - wallWidth / 2f, (tether.TipPosition - Origin).x, 0.01f, "tip did not stop on the wall face");
            Assert.IsNull(tether.Joint);

            yield return WaitForState(tether, Tether.TetherState.Idle, 20);
            Assert.AreEqual(Tether.TetherState.Idle, tether.State);
        }

        [UnityTest]
        public IEnumerator TipRetractsOnHittingUngrabbableTarget()
        {
            Tether tether = CreatePlayer(Vector2.zero);
            TestGrabbable target = CreateGrabbable(new Vector2(3f, 0f), canBeGrabbed: false);

            yield return new WaitForFixedUpdate();
            tether.Press(Origin + new Vector2(10f, 0f));
            yield return WaitForState(tether, Tether.TetherState.Retracting, 50);

            Assert.AreEqual(Tether.TetherState.Retracting, tether.State);
            Assert.AreEqual(2.5f, (tether.TipPosition - Origin).x, 0.01f, "tip did not stop on the target");
            Assert.AreEqual(0, target.GrabbedCount);
            Assert.IsNull(tether.Joint);
            Assert.IsNull(target.GetComponent<SlingDamage>());
        }

        // ---------- grabbing ----------

        [UnityTest]
        public IEnumerator GrabInsideRopeLengthLeavesRopeSlack()
        {
            yield return GrabAndFling(1.5f, 3f);
        }

        [UnityTest]
        public IEnumerator GrabBeyondRopeLengthPullsBodyInToRopeLength()
        {
            yield return GrabAndFling(4f, 3f);
        }

        [UnityTest]
        public IEnumerator RopeLongerThanGrabReach()
        {
            yield return GrabAndFling(4f, 7f);
        }

        /// <summary>
        /// Grab a body <paramref name="grabDistance"/> away (within max distance) with the rope length set to
        /// <paramref name="ropeLength"/> (not the max distance): the joint length is the rope length regardless
        /// of the grab distance. Grabbed inside the rope length the rope is slack; grabbed beyond it the body
        /// is pulled in to the rope length. Flinging the body outward stops it at the rope length.
        /// </summary>
        private IEnumerator GrabAndFling(float grabDistance, float ropeLength)
        {
            Tether tether = CreatePlayer(Vector2.zero);
            SetRopeLength(tether, ropeLength);
            TestGrabbable target = CreateGrabbable(new Vector2(grabDistance, 0f));
            Rigidbody2D body = target.Body;
            Rigidbody2D playerBody = tether.GetComponent<Rigidbody2D>();
            Assert.Less(grabDistance, tether.MaxDistance - 0.5f, "test premise: grab well inside max distance");
            Assert.Greater(Mathf.Abs(ropeLength - tether.MaxDistance), 0.5f, "test premise: rope length differs from max distance");
            Assert.Greater(Mathf.Abs(ropeLength - grabDistance), 0.5f, "test premise: grab clearly inside or beyond the rope length");

            yield return ShootAndAttach(tether, target);

            Assert.AreEqual(1, target.GrabbedCount);
            Assert.AreSame(target, tether.Grabbed);
            DistanceJoint2D joint = tether.Joint;
            Assert.IsNotNull(joint);
            Assert.AreSame(body, joint.connectedBody);
            Assert.IsTrue(joint.maxDistanceOnly);
            Assert.AreEqual(ropeLength, joint.distance, Tolerance, "joint length is not the rope length");

            yield return Steps(10);
            float rested = Vector2.Distance(playerBody.position, body.position);
            if (grabDistance < ropeLength)
            {
                // Slack: nothing pulls the body in to the grab point or out to the rope length.
                Assert.AreEqual(grabDistance, rested, 0.01f, "slack rope moved the body");
                Assert.Less(body.linearVelocity.magnitude, 0.01f, "slack rope pulled the body");
            }
            else
            {
                // Grabbed beyond the rope: pulled in to the rope length, not past it.
                Assert.AreEqual(ropeLength, rested, 0.05f, "body not pulled in to the rope length");
                Assert.Less(body.linearVelocity.magnitude, 5f, "pull-in was explosive");
                Assert.Less(playerBody.linearVelocity.magnitude, 5f, "pull-in was explosive");
            }

            // Fling the body away: it goes out to the rope length but the joint never lets it get farther.
            body.linearVelocity = new Vector2(10f, 6f);
            float farthest = 0f;
            for (int i = 0; i < 50; i++)
            {
                yield return new WaitForFixedUpdate();
                farthest = Mathf.Max(farthest, Vector2.Distance(playerBody.position, body.position));
            }
            Assert.LessOrEqual(farthest, ropeLength + 0.1f, "joint let the body get past the rope length");
            Assert.Greater(farthest, ropeLength - 0.1f, "rope went taut before the rope length");
            Assert.Greater(playerBody.linearVelocity.magnitude, 0.1f, "body did not pull the player along");

            tether.Release();
            Assert.AreEqual(Tether.TetherState.Idle, tether.State);
            Assert.AreEqual(1, target.ReleasedCount);
            Assert.IsNull(tether.Joint);
            yield return null;
            Assert.IsNull(tether.GetComponent<DistanceJoint2D>(), "joint not destroyed");
        }

        // ---------- damage while grabbed ----------

        /// <summary>Grab a body, then send it into a damageable at <paramref name="speed"/>; returns the hits.</summary>
        private IEnumerator GrabbedImpact(float mass, float speed, List<float> hitsOut)
        {
            Tether tether = CreatePlayer(Vector2.zero);
            TestGrabbable target = CreateGrabbable(new Vector2(3f, 0f), mass: mass);
            yield return ShootAndAttach(tether, target);

            Assert.IsTrue(speed > tether.FastSpeedThreshold * 1.5f || speed < tether.FastSpeedThreshold * 0.75f, "test premise: speed clearly above or below the threshold");
            // Created after the grab so the tip didn't hit it. Between the player and the body:
            // the body moves inward, which the max-distance-only joint doesn't resist.
            TestDamageable wall = CreateDamageable(new Vector2(1.7f, 0f), new Vector2(0.2f, 2f));
            target.Body.linearVelocity = new Vector2(-speed, 0f);
            yield return Steps(25);

            hitsOut.AddRange(wall.Hits);
            tether.Release();
            TearDown();
            yield return null; // let the destroys happen before the next run
        }

        [UnityTest]
        public IEnumerator FastGrabbedBodyDamagesOnImpactScalingWithMomentum()
        {
            var light = new List<float>();
            var heavy = new List<float>();
            var faster = new List<float>();
            yield return GrabbedImpact(1f, 12f, light);
            yield return GrabbedImpact(2f, 12f, heavy);
            yield return GrabbedImpact(1f, 18f, faster);

            Assert.AreEqual(1, light.Count, "expected exactly one hit per contact");
            Assert.AreEqual(1, heavy.Count, "expected exactly one hit per contact");
            Assert.AreEqual(1, faster.Count, "expected exactly one hit per contact");

            // damage = factor * mass * impact speed (default factor 1).
            Assert.AreEqual(1f * 1f * 12f, light[0], 12f * 0.05f);
            Assert.AreEqual(1f * 2f * 12f, heavy[0], 24f * 0.05f);
            Assert.AreEqual(1f * 1f * 18f, faster[0], 18f * 0.05f);
        }

        [UnityTest]
        public IEnumerator SlowGrabbedBodyDoesNotDamage()
        {
            var hits = new List<float>();
            yield return GrabbedImpact(1f, 2f, hits); // below the default threshold of 3.5
            Assert.AreEqual(0, hits.Count);
        }

        // ---------- throwing ----------

        [UnityTest]
        public IEnumerator FastReleaseAppliesBaseEffectDoubleSpeedAndDamage()
        {
            Tether tether = CreatePlayer(Vector2.zero);
            TestGrabbable target = CreateGrabbable(new Vector2(3f, 0f));
            target.gameObject.AddComponent<BaseEnemyThrowEffectSource>();
            TestDamageable wall = CreateDamageable(new Vector2(3f, 3f), new Vector2(2f, 0.2f));
            Rigidbody2D body = target.Body;

            yield return ShootAndAttach(tether, target);
            SlingDamage sling = body.GetComponent<SlingDamage>();
            Assert.IsNotNull(sling, "SlingDamage not added on grab");

            Assert.Greater(10f, tether.FastSpeedThreshold, "test premise");
            body.linearVelocity = new Vector2(0f, 10f); // above the threshold
            tether.Release();

            Assert.AreEqual(1, target.ReleasedCount);
            Assert.IsNull(tether.Joint);
            Assert.AreEqual(20f, body.linearVelocity.y, Tolerance, "speed not doubled");
            Assert.AreEqual(0f, body.linearVelocity.x, Tolerance);
            Assert.AreEqual(2f, sling.DamageMultiplier, Tolerance, "damage not doubled");
            Assert.IsTrue(sling.IsThrown);
            Assert.IsTrue(sling.IsDamaging);

            yield return Steps(25);

            Assert.AreEqual(1, wall.Hits.Count, "expected exactly one hit");
            // factor 1 * multiplier 2 * mass 1 * impact speed 20.
            Assert.AreEqual(40f, wall.Hits[0], 40f * 0.05f);

            // Stopped by the wall: below the threshold, so the effect and damaging state are over.
            Assert.LessOrEqual(body.linearVelocity.magnitude, sling.SpeedThreshold);
            Assert.IsFalse(sling.IsThrown);
            Assert.IsFalse(sling.IsDamaging);
            Assert.AreEqual(1f, sling.DamageMultiplier, Tolerance);
        }

        [UnityTest]
        public IEnumerator SlowReleaseKeepsVelocityWithoutEffect()
        {
            Tether tether = CreatePlayer(Vector2.zero);
            TestGrabbable target = CreateGrabbable(new Vector2(3f, 0f));
            target.gameObject.AddComponent<BaseEnemyThrowEffectSource>();
            TestDamageable wall = CreateDamageable(new Vector2(3f, 2f), new Vector2(2f, 0.2f));
            Rigidbody2D body = target.Body;

            yield return ShootAndAttach(tether, target);
            SlingDamage sling = body.GetComponent<SlingDamage>();

            Assert.Less(2f, tether.FastSpeedThreshold, "test premise");
            body.linearVelocity = new Vector2(0f, 2f); // below the threshold
            tether.Release();

            Assert.AreEqual(1, target.ReleasedCount);
            Assert.AreEqual(2f, body.linearVelocity.y, Tolerance, "velocity changed on a slow release");
            Assert.AreEqual(1f, sling.DamageMultiplier, Tolerance);
            Assert.IsFalse(sling.IsThrown);
            Assert.IsFalse(sling.IsDamaging);

            yield return Steps(25);
            Assert.AreEqual(0, wall.Hits.Count, "slow throw dealt damage");
        }
    }
}
