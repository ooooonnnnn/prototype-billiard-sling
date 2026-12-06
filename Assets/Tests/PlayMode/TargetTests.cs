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

        /// <summary>Top centre of a collider, where a projectile coming straight down touches it.</summary>
        private static Vector2 Top(Collider2D zone) => new Vector2(zone.bounds.center.x, zone.bounds.max.y);

        /// <summary>The first hittable zone of a target and its score.</summary>
        private static Collider2D FirstZone(Target target, out int score)
        {
            Assert.Greater(target.HittableZones.Count, 0);
            Target.ZoneScore entry = target.HittableZones[0];
            score = entry.score;
            return entry.zone;
        }

        private IEnumerator HitFromAbove(Collider2D zone)
        {
            CreateProjectile(Top(zone) - Origin + Vector2.up * 3f, Vector2.down * FastSpeed);
            yield return Steps(40);
        }

        // ---------- tests ----------

        [Test]
        public void Prefabs_RootHoldsZoneScores_StaticObstacleColliders()
        {
            var go = Spawn("Assets/Prefabs/Target.prefab", Vector2.zero);
            var target = go.GetComponent<Target>();
            var rootBody = go.GetComponent<Rigidbody2D>();
            Assert.IsNotNull(rootBody);
            Assert.AreEqual(RigidbodyType2D.Static, rootBody.bodyType);
            Assert.AreEqual(Vector3.one, go.transform.localScale);

            int obstacle = LayerMask.NameToLayer(EnemyLayers.Obstacle);
            var colliders = go.GetComponentsInChildren<Collider2D>();
            int hittable = 0;
            foreach (var c in colliders)
            {
                Assert.AreEqual(obstacle, c.gameObject.layer, c.name);
                Assert.AreSame(rootBody, c.attachedRigidbody, c.name);
                Assert.AreEqual("Bouncy", c.sharedMaterial != null ? c.sharedMaterial.name : null, c.name);
                if (target.ZoneScores.ContainsKey(c))
                    hittable++;
            }
            Assert.GreaterOrEqual(hittable, 1);
            Assert.AreEqual(target.ZoneScores.Count, hittable, "every zone is a collider of the target");
            Assert.Less(hittable, colliders.Length, "the target has a non-hittable collider");

            var group = Spawn("Assets/Prefabs/TargetGroup.prefab", new Vector2(0f, 20f)).GetComponent<TargetGroup>();
            Assert.GreaterOrEqual(group.Targets.Count, 2);
            Assert.IsNotNull(group.FinalTarget);
            CollectionAssert.Contains((ICollection)new List<Target>(group.Targets), group.FinalTarget);
        }

        [UnityTest]
        public IEnumerator FastProjectile_OnEachZone_ScoresThatZonesValueOnce()
        {
            var target = Spawn("Assets/Prefabs/Target.prefab", Vector2.zero).GetComponent<Target>();
            Collider2D prefabZone = FirstZone(target, out int prefabScore);

            // A second zone, 5 units to the right, with its own score (the root's static body receives its hits too).
            var extra = new GameObject("ExtraZone");
            extra.layer = target.gameObject.layer;
            extra.transform.SetParent(target.transform, false);
            extra.transform.localPosition = new Vector3(5f, 0f, 0f);
            var extraZone = extra.AddComponent<BoxCollider2D>();
            const int extraScore = 7;
            target.SetZoneScore(extraZone, extraScore);
            Assert.AreNotEqual(prefabScore, extraScore);
            yield return new WaitForFixedUpdate();

            yield return HitFromAbove(prefabZone);
            Assert.AreEqual(1, gained.Count);
            Assert.AreEqual(prefabScore, gained[0].amount);
            Assert.Less(Vector2.Distance(Top(prefabZone), gained[0].position), 0.2f);

            gained.Clear();
            yield return HitFromAbove(extraZone);
            Assert.AreEqual(1, gained.Count);
            Assert.AreEqual(extraScore, gained[0].amount);
            Assert.Less(Vector2.Distance(Top(extraZone), gained[0].position), 0.2f);
        }

        [UnityTest]
        public IEnumerator FastProjectile_OnColliderNotInDictionary_ScoresNothing()
        {
            var target = Spawn("Assets/Prefabs/Target.prefab", Vector2.zero).GetComponent<Target>();
            Collider2D frame = null;
            foreach (var c in target.GetComponentsInChildren<Collider2D>())
                if (!target.ZoneScores.ContainsKey(c))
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
        public IEnumerator SlowOrUnarmedProjectile_OnZone_ScoresNothing()
        {
            var slowTarget = Spawn("Assets/Prefabs/Target.prefab", Vector2.zero).GetComponent<Target>();
            var slow = CreateProjectile(Top(FirstZone(slowTarget, out _)) - Origin + Vector2.up * 1f, Vector2.down * SlowSpeed);
            Assert.IsFalse(slow.IsArmed);

            var unarmedTarget = Spawn("Assets/Prefabs/Target.prefab", new Vector2(20f, 0f)).GetComponent<Target>();
            CreateProjectile(Top(FirstZone(unarmedTarget, out _)) - Origin + Vector2.up * 3f, Vector2.down * FastSpeed, armed: false);
            yield return Steps(40);

            Assert.AreEqual(0, gained.Count);
        }

        [UnityTest]
        public IEnumerator Group_FinalTarget_ScoresZonePlusBonus_OtherTarget_PlainZoneScore()
        {
            var group = Spawn("Assets/Prefabs/TargetGroup.prefab", Vector2.zero).GetComponent<TargetGroup>();
            Target final = group.FinalTarget;
            Target other = null;
            foreach (var t in group.Targets)
                if (t != final)
                    other = t;
            Assert.IsNotNull(final);
            Assert.IsNotNull(other);
            Collider2D finalZone = FirstZone(final, out int finalScore);
            Collider2D otherZone = FirstZone(other, out int otherScore);
            Assert.Greater(group.FinalTargetBonus, 0);

            yield return HitFromAbove(finalZone);
            Assert.AreEqual(1, gained.Count);
            Assert.AreEqual(finalScore + group.FinalTargetBonus, gained[0].amount);

            gained.Clear();
            yield return HitFromAbove(otherZone);
            Assert.AreEqual(1, gained.Count);
            Assert.AreEqual(otherScore, gained[0].amount);
        }
    }
}
