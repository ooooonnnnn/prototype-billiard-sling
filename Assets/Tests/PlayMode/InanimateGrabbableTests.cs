using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BilliardSling.Tests
{
    public class InanimateGrabbableTests
    {
        private const float Tolerance = 1e-3f;

        // Built far away from any scene content other tests may leave loaded (Level01).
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

        /// <summary>Like the Grabbable prefab: dynamic body, 1x1 box, InanimateGrabbable, SlingDamage.</summary>
        private InanimateGrabbable CreateGrabbable(Vector2 position, float mass = 1f)
        {
            var go = Track(new GameObject("TestInanimateGrabbable"));
            go.transform.position = Origin + position;
            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.mass = mass;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.freezeRotation = true;
            go.AddComponent<BoxCollider2D>().size = Vector2.one;
            go.AddComponent<SlingDamage>();
            return go.AddComponent<InanimateGrabbable>();
        }

        private TestDamageable CreateDamageable(Vector2 center, Vector2 size)
        {
            var go = Track(new GameObject("TestWall"));
            go.transform.position = Origin + center;
            go.AddComponent<BoxCollider2D>().size = size;
            return go.AddComponent<TestDamageable>();
        }

        private static IEnumerator Steps(int count)
        {
            for (int i = 0; i < count; i++)
                yield return new WaitForFixedUpdate();
        }

        private static IEnumerator ShootAndAttach(Tether tether, InanimateGrabbable target)
        {
            yield return new WaitForFixedUpdate();
            tether.Press(target.transform.position);
            for (int i = 0; i < 50 && tether.State != Tether.TetherState.Attached; i++)
                yield return new WaitForFixedUpdate();
            Assert.AreEqual(Tether.TetherState.Attached, tether.State, "did not attach");
        }

        // ---------- tests ----------

        [UnityTest]
        public IEnumerator TetherGrabsInanimateGrabbable()
        {
            Tether tether = CreatePlayer(Vector2.zero);
            InanimateGrabbable target = CreateGrabbable(new Vector2(3f, 0f));
            Assert.IsTrue(target.CanBeGrabbed);
            Assert.AreSame(target.GetComponent<Rigidbody2D>(), target.Body);

            yield return ShootAndAttach(tether, target);

            Assert.AreSame(target, tether.Grabbed);
            Assert.IsNotNull(tether.Joint);
            Assert.AreSame(target.Body, tether.Joint.connectedBody);
            Assert.IsTrue(target.Body.GetComponent<SlingDamage>().IsHeld);

            tether.Release();
            Assert.AreEqual(Tether.TetherState.Idle, tether.State);
            Assert.IsNull(tether.Joint);
            Assert.IsTrue(target.CanBeGrabbed, "still grabbable after release");
        }

        /// <summary>Grab a body, then send it into a damageable at <paramref name="speed"/>; collects the hits.</summary>
        private IEnumerator HeldImpact(float mass, float speed, List<float> hitsOut)
        {
            Tether tether = CreatePlayer(Vector2.zero);
            InanimateGrabbable target = CreateGrabbable(new Vector2(3f, 0f), mass);
            yield return ShootAndAttach(tether, target);

            Assert.Greater(speed, tether.FastSpeedThreshold * 1.5f, "test premise: clearly fast");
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
        public IEnumerator FastSwungGrabbableDamagesScalingWithMomentum()
        {
            var light = new List<float>();
            var heavy = new List<float>();
            var faster = new List<float>();
            yield return HeldImpact(1f, 12f, light);
            yield return HeldImpact(2f, 12f, heavy);
            yield return HeldImpact(1f, 18f, faster);

            Assert.AreEqual(1, light.Count, "expected exactly one hit per contact");
            Assert.AreEqual(1, heavy.Count, "expected exactly one hit per contact");
            Assert.AreEqual(1, faster.Count, "expected exactly one hit per contact");

            // damage = factor * mass * impact speed (default factor 1).
            Assert.AreEqual(12f, light[0], 12f * 0.05f);
            Assert.AreEqual(24f, heavy[0], 24f * 0.05f);
            Assert.AreEqual(18f, faster[0], 18f * 0.05f);
        }

        [UnityTest]
        public IEnumerator FastThrowHasNoEffectButStillDamages()
        {
            Tether tether = CreatePlayer(Vector2.zero);
            InanimateGrabbable target = CreateGrabbable(new Vector2(3f, 0f), mass: 2f);
            TestDamageable wall = CreateDamageable(new Vector2(3f, 3f), new Vector2(2f, 0.2f));
            Rigidbody2D body = target.Body;
            Assert.IsNull(target.GetComponent<IThrowEffectSource>(), "test premise: no throw effect source");

            yield return ShootAndAttach(tether, target);
            SlingDamage sling = body.GetComponent<SlingDamage>();

            Assert.Greater(10f, tether.FastSpeedThreshold, "test premise");
            body.linearVelocity = new Vector2(0f, 10f); // above the threshold
            tether.Release();

            // No effect: velocity not doubled, multiplier stays 1, but the throw is armed.
            Assert.AreEqual(10f, body.linearVelocity.y, Tolerance, "velocity changed by a throw effect");
            Assert.AreEqual(0f, body.linearVelocity.x, Tolerance);
            Assert.AreEqual(1f, sling.DamageMultiplier, Tolerance, "damage multiplier changed");
            Assert.IsTrue(sling.IsThrown);
            Assert.IsTrue(sling.IsDamaging);

            yield return Steps(25);

            Assert.AreEqual(1, wall.Hits.Count, "expected exactly one hit");
            // factor 1 * multiplier 1 * mass 2 * impact speed 10.
            Assert.AreEqual(20f, wall.Hits[0], 20f * 0.05f);
            Assert.IsFalse(sling.IsThrown);
            Assert.AreEqual(1f, sling.DamageMultiplier, Tolerance);
        }
    }
}
