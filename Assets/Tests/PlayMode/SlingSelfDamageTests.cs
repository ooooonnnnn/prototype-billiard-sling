using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BilliardSling.Tests
{
    /// <summary>A slung body that has an IDamageable takes the same damage it deals.</summary>
    public class SlingSelfDamageTests
    {
        private const float Threshold = 5f;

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

        private GameObject Track(GameObject go)
        {
            created.Add(go);
            return go;
        }

        /// <summary>A held SlingDamage body moving at <paramref name="speed"/> toward a damageable wall.</summary>
        private SlingDamage CreateSlung(float mass, float speed)
        {
            var go = Track(new GameObject("TestSlung"));
            go.transform.position = Origin;
            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.mass = mass;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.freezeRotation = true;
            go.AddComponent<CircleCollider2D>().radius = 0.5f;
            var sling = go.AddComponent<SlingDamage>();
            sling.Configure(Threshold, 1f);
            body.linearVelocity = new Vector2(speed, 0f);
            sling.BeginHold();
            return sling;
        }

        private TestDamageable CreateWall()
        {
            var go = Track(new GameObject("TestWall"));
            go.transform.position = Origin + new Vector2(2f, 0f);
            go.AddComponent<BoxCollider2D>().size = new Vector2(0.2f, 2f);
            return go.AddComponent<TestDamageable>();
        }

        private static IEnumerator Steps(int count)
        {
            for (int i = 0; i < count; i++)
                yield return new WaitForFixedUpdate();
        }

        [UnityTest]
        public IEnumerator SlungDamageableTakesSameDamageAsTarget()
        {
            SlingDamage sling = CreateSlung(2f, 12f);
            var self = sling.gameObject.AddComponent<TestDamageable>();
            TestDamageable wall = CreateWall();
            yield return Steps(25);

            Assert.AreEqual(1, wall.Hits.Count, "expected exactly one hit on the target");
            Assert.AreEqual(1, self.Hits.Count, "expected exactly one self hit");
            Assert.Greater(wall.Hits[0], 0f);
            Assert.AreEqual(wall.Hits[0], self.Hits[0], 1e-4f, "self damage differs from target damage");
        }

        [UnityTest]
        public IEnumerator SlungBodyWithoutDamageableIsUnaffected()
        {
            SlingDamage sling = CreateSlung(2f, 12f);
            TestDamageable wall = CreateWall();
            yield return Steps(25);

            Assert.AreEqual(1, wall.Hits.Count, "expected exactly one hit on the target");
            Assert.IsNull(sling.GetComponentInParent<IDamageable>());
        }

        [UnityTest]
        public IEnumerator NoSelfDamageBelowThreshold()
        {
            SlingDamage sling = CreateSlung(2f, Threshold * 0.5f);
            var self = sling.gameObject.AddComponent<TestDamageable>();
            TestDamageable wall = CreateWall();
            yield return Steps(50);

            Assert.AreEqual(0, wall.Hits.Count);
            Assert.AreEqual(0, self.Hits.Count);
        }

        [UnityTest]
        public IEnumerator SelfDamageCanKillSlungHealthCleanly()
        {
            SlingDamage sling = CreateSlung(10f, 15f); // 150 damage > default max health 100
            var health = sling.gameObject.AddComponent<Health>();
            TestDamageable wall = CreateWall();
            yield return Steps(25);

            Assert.AreEqual(1, wall.Hits.Count);
            Assert.IsTrue(health.IsDead, "slung body should have died from its own impact");
            Assert.AreEqual(0f, health.CurrentHealth);
        }
    }
}
