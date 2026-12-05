using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BilliardSling.Tests
{
    /// <summary>Target.prefab / TargetGroup.prefab scoring through ScoreEvents (objects built far from the origin).</summary>
    public class TargetTests
    {
        private const float Threshold = 5f;
        private const float FastSpeed = 15f;
        private const float SlowSpeed = 3f;

        private static readonly Vector2 Origin = new Vector2(1000f, 1000f);
        private readonly List<GameObject> created = new List<GameObject>();
        private readonly List<(int amount, Vector2 position)> gained = new List<(int, Vector2)>();

        [SetUp]
        public void SetUp()
        {
            gained.Clear();
            ScoreEvents.ScoreGained += OnScoreGained;
        }

        [TearDown]
        public void TearDown()
        {
            ScoreEvents.ScoreGained -= OnScoreGained;
            foreach (GameObject go in created)
                if (go != null)
                    Object.Destroy(go);
            created.Clear();
        }

        private void OnScoreGained(int amount, Vector2 position) => gained.Add((amount, position));

        // ---------- helpers ----------

        private GameObject Spawn(string prefabPath, Vector2 position)
        {
#if UNITY_EDITOR
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Assert.IsNotNull(prefab, prefabPath);
            var go = Object.Instantiate(prefab, Origin + position, Quaternion.identity);
            created.Add(go);
            return go;
#else
            Assert.Ignore("Needs the Editor to load prefabs.");
            return null;
#endif
        }

        /// <summary>A projectile: dynamic body (r 0.5 circle) with SlingDamage; armed = thrown at its current velocity.</summary>
        private SlingDamage CreateProjectile(Vector2 position, Vector2 velocity, bool armed = true)
        {
            var go = new GameObject("TestProjectile");
            created.Add(go);
            go.transform.position = Origin + position;
            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.freezeRotation = true;
            go.AddComponent<CircleCollider2D>().radius = 0.5f;
            var sling = go.AddComponent<SlingDamage>();
            sling.Configure(Threshold, 1f);
            body.linearVelocity = velocity;
            if (armed)
            {
                // A throw: armed after release while at or above the threshold.
                sling.BeginHold();
                sling.EndHold();
            }
            return sling;
        }

        private static IEnumerator Steps(int count)
        {
            for (int i = 0; i < count; i++)
                yield return new WaitForFixedUpdate();
        }

        private static Vector2 HittableTop(GameObject target)
        {
            // The Hittable circle's top, where a projectile coming straight down touches it.
            var circle = target.GetComponentInChildren<HittableCollider>().GetComponent<CircleCollider2D>();
            return (Vector2)circle.transform.position + circle.offset + Vector2.up * circle.radius;
        }

        // ---------- tests ----------

        [Test]
        public void Prefabs_HaveHittableAndNonHittableStaticObstacleColliders()
        {
            var target = Spawn("Assets/Prefabs/Target.prefab", Vector2.zero);
            int obstacle = LayerMask.NameToLayer(EnemyLayers.Obstacle);
            var colliders = target.GetComponentsInChildren<Collider2D>();
            Assert.GreaterOrEqual(colliders.Length, 2);
            int hittable = 0;
            foreach (var c in colliders)
            {
                Assert.AreEqual(obstacle, c.gameObject.layer, c.name);
                Assert.IsNull(c.attachedRigidbody, c.name);
                Assert.AreEqual("Bouncy", c.sharedMaterial != null ? c.sharedMaterial.name : null, c.name);
                if (c.GetComponent<HittableCollider>() != null)
                    hittable++;
            }
            Assert.GreaterOrEqual(hittable, 1);
            Assert.Less(hittable, colliders.Length);
            Assert.AreEqual(Vector3.one, target.transform.localScale);

            var group = Spawn("Assets/Prefabs/TargetGroup.prefab", new Vector2(0f, 20f)).GetComponent<TargetGroup>();
            Assert.GreaterOrEqual(group.Targets.Count, 2);
            Assert.IsNotNull(group.FinalTarget);
            CollectionAssert.Contains((ICollection)new List<Target>(group.Targets), group.FinalTarget);
        }

        [UnityTest]
        public IEnumerator FastProjectile_OnHittable_ScoresOnce()
        {
            var target = Spawn("Assets/Prefabs/Target.prefab", Vector2.zero);
            int score = target.GetComponentInChildren<HittableCollider>().ScoreValue;
            Vector2 top = HittableTop(target);
            CreateProjectile(top - Origin + Vector2.up * 3f, Vector2.down * FastSpeed);
            yield return Steps(40);

            Assert.AreEqual(1, gained.Count);
            Assert.AreEqual(score, gained[0].amount);
            Assert.Less(Vector2.Distance(top, gained[0].position), 0.2f);
        }

        [UnityTest]
        public IEnumerator FastProjectile_OnNonHittable_ScoresNothing()
        {
            var target = Spawn("Assets/Prefabs/Target.prefab", Vector2.zero);
            Collider2D frame = null;
            foreach (var c in target.GetComponentsInChildren<Collider2D>())
                if (c.GetComponent<HittableCollider>() == null)
                    frame = c;
            Assert.IsNotNull(frame);

            // Straight up into the frame's bottom.
            var projectile = CreateProjectile(new Vector2(frame.bounds.center.x, frame.bounds.min.y) - Origin + Vector2.down * 3f,
                Vector2.up * FastSpeed);
            yield return Steps(40);

            Assert.AreEqual(0, gained.Count);
            Assert.Less(projectile.Body.linearVelocity.y, 0f, "bounced off the frame");
        }

        [UnityTest]
        public IEnumerator SlowOrUnarmedProjectile_OnHittable_ScoresNothing()
        {
            var slowTarget = Spawn("Assets/Prefabs/Target.prefab", Vector2.zero);
            var slow = CreateProjectile(HittableTop(slowTarget) - Origin + Vector2.up * 1f, Vector2.down * SlowSpeed);
            Assert.IsFalse(slow.IsArmed);

            var unarmedTarget = Spawn("Assets/Prefabs/Target.prefab", new Vector2(20f, 0f));
            CreateProjectile(HittableTop(unarmedTarget) - Origin + Vector2.up * 3f, Vector2.down * FastSpeed, armed: false);
            yield return Steps(40);

            Assert.AreEqual(0, gained.Count);
        }

        [UnityTest]
        public IEnumerator Group_FinalTarget_ScoresPlusBonus_OtherTarget_PlainScore()
        {
            var group = Spawn("Assets/Prefabs/TargetGroup.prefab", Vector2.zero).GetComponent<TargetGroup>();
            Target final = group.FinalTarget;
            Target other = null;
            foreach (var t in group.Targets)
                if (t != final)
                    other = t;
            Assert.IsNotNull(final);
            Assert.IsNotNull(other);
            int finalScore = final.GetComponentInChildren<HittableCollider>().ScoreValue;
            int otherScore = other.GetComponentInChildren<HittableCollider>().ScoreValue;
            Assert.Greater(group.FinalTargetBonus, 0);

            CreateProjectile(HittableTop(final.gameObject) - Origin + Vector2.up * 3f, Vector2.down * FastSpeed);
            yield return Steps(40);
            Assert.AreEqual(1, gained.Count);
            Assert.AreEqual(finalScore + group.FinalTargetBonus, gained[0].amount);

            gained.Clear();
            CreateProjectile(HittableTop(other.gameObject) - Origin + Vector2.up * 3f, Vector2.down * FastSpeed);
            yield return Steps(40);
            Assert.AreEqual(1, gained.Count);
            Assert.AreEqual(otherScore, gained[0].amount);
        }
    }
}
