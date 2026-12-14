using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EnemyState = BilliardSling.BodySlingEnemy.EnemyState;

namespace BilliardSling.Tests
{
    /// <summary>
    /// BodySlingEnemy.prefab: launch, walls, chains, corpses and score, against numbers computed from
    /// the spec (objects built far from the origin; the enemies don't wander, so the numbers are exact).
    /// </summary>
    public class BodySlingEnemyTests
    {
        private const string PrefabPath = "Assets/Prefabs/BodySling/BodySlingEnemy.prefab";
        private const float Deceleration = 10.902f;
        private const float SpeedFactor = 0.75f;
        private const float StopSpeed = 2.5f;

        private static readonly Vector2 Origin = new Vector2(1000f, 1000f);
        private readonly List<Object> created = new List<Object>();
        private readonly List<(int amount, Vector2 position)> gained = new List<(int, Vector2)>();
        private BodySlingEnemySettings stillSettings;
        private int bounces;
        private float originalFixedDeltaTime;

        [SetUp]
        public void SetUp()
        {
            originalFixedDeltaTime = Time.fixedDeltaTime;
            gained.Clear();
            bounces = 0;
            stillSettings = null;
            ScoreEvents.ScoreGained += OnScoreGained;
            BodySlingEvents.Bounced += OnBounced;
        }

        [TearDown]
        public void TearDown()
        {
            Time.fixedDeltaTime = originalFixedDeltaTime;
            ScoreEvents.ScoreGained -= OnScoreGained;
            BodySlingEvents.Bounced -= OnBounced;
            foreach (Object item in created)
                if (item != null)
                    Object.DestroyImmediate(item);
            created.Clear();
        }

        private void OnScoreGained(int amount, Vector2 position) => gained.Add((amount, position));
        private void OnBounced() => bounces++;

        // ---------- helpers ----------

        private BodySlingEnemy Spawn(Vector2 position)
        {
#if UNITY_EDITOR
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<BodySlingEnemy>(PrefabPath);
            BodySlingEnemy enemy = Object.Instantiate(prefab, Origin + position, Quaternion.identity);
            created.Add(enemy.gameObject);

            FieldInfo field = typeof(BodySlingEnemy).GetField("settings", BindingFlags.NonPublic | BindingFlags.Instance);
            if (stillSettings == null)
            {
                stillSettings = Object.Instantiate((BodySlingEnemySettings)field.GetValue(enemy));
                stillSettings.wanderSpeed = 0f;
                created.Add(stillSettings);
            }
            field.SetValue(enemy, stillSettings);
            return enemy;
#else
            Assert.Ignore("Needs the Editor to load prefabs.");
            return null;
#endif
        }

        private void CreateWall(Vector2 position, Vector2 size)
        {
            var wall = new GameObject("TestWall") { layer = LayerMask.NameToLayer("Obstacle") };
            created.Add(wall);
            wall.transform.position = Origin + position;
            wall.AddComponent<BoxCollider2D>().size = size;
        }

        private static float HealthOf(BodySlingEnemy enemy) => enemy.GetComponent<Health>().CurrentHealth;

        /// <summary>Internal speed left after visibly travelling a distance: v² = v0² - 2a·d/0.75.</summary>
        private static float SpeedAfter(float launchSpeed, float distance) =>
            Mathf.Sqrt(launchSpeed * launchSpeed - 2f * Deceleration * distance / SpeedFactor);

        private static IEnumerator Steps(int count)
        {
            for (int i = 0; i < count; i++)
                yield return new WaitForFixedUpdate();
        }

        // ---------- tests ----------

        [UnityTest]
        public IEnumerator Launch_DistanceAndDurationMatchSpec_AtAnyPhysicsRate()
        {
            foreach ((float speed, float step) in new[] { (15f, 0.02f), (30.5f, 0.02f), (30.5f, 0.01f) })
            {
                Time.fixedDeltaTime = step;
                yield return Steps(2);
                BodySlingEnemy enemy = Spawn(Vector2.zero);
                enemy.HitByBody(Vector2.right, speed, 0f);

                float elapsed = 0f;
                float topSpeed = 0f;
                Vector2 previous = enemy.Position;
                while (enemy.State == EnemyState.Launched && elapsed < 5f)
                {
                    yield return new WaitForFixedUpdate();
                    elapsed += step;
                    topSpeed = Mathf.Max(topSpeed, (enemy.Position.x - previous.x) / step);
                    previous = enemy.Position;
                }

                float expectedTime = (speed - StopSpeed) / Deceleration;
                float expectedDistance = SpeedFactor * (speed * speed - StopSpeed * StopSpeed) / (2f * Deceleration);
                float distance = enemy.Position.x - Origin.x;
                Debug.Log($"launch {speed} u/s, step {step}: distance {distance:F3} (spec {expectedDistance:F3}), " +
                          $"time {elapsed:F2} (spec {expectedTime:F3}), visible top speed {topSpeed:F2}");
                Assert.AreEqual(expectedDistance, distance, 0.12f);
                Assert.AreEqual(expectedTime, elapsed, step + 0.001f);
                Assert.AreEqual(speed * SpeedFactor, topSpeed, 0.2f);
                Assert.AreEqual(Origin.y, enemy.Position.y, 0.001f);
                Assert.AreEqual(EnemyState.Stagger, enemy.State);

                yield return Steps(Mathf.CeilToInt(0.45f / step) + 1);
                Assert.AreEqual(EnemyState.Wander, enemy.State);
                Object.DestroyImmediate(enemy.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator Wall_ReflectsWithSpecFactor_DamagesAndNeverScores()
        {
            CreateWall(new Vector2(4f, 0f), new Vector2(1f, 30f));
            BodySlingEnemy enemy = Spawn(Vector2.zero);
            enemy.HitByBody(new Vector2(1f, 1f), 15f, 0f);

            Vector2 before = enemy.Velocity;
            for (int i = 0; i < 50 && enemy.Velocity.x > 0f; i++)
            {
                before = enemy.Velocity;
                yield return new WaitForFixedUpdate();
            }

            Debug.Log($"wall: {before} -> {enemy.Velocity}");
            Assert.Less(enemy.Velocity.x, 0f, "bounced");
            Assert.AreEqual(0.65f, -enemy.Velocity.x / before.x, 0.03f);
            Assert.AreEqual(1f, enemy.Velocity.y / before.y, 0.03f);
            Assert.AreEqual(1, bounces);
            Assert.AreEqual(24f - 4f, HealthOf(enemy), 0.001f, "'hit' tier wall damage");
            Assert.IsEmpty(gained);
        }

        [UnityTest]
        public IEnumerator FastestLaunch_NeverPassesThinWallOrEnemy()
        {
            CreateWall(new Vector2(8f, 0f), new Vector2(0.05f, 10f));
            for (int i = 0; i < 8; i++)
            {
                // Different start offsets: the substeps meet the wall / enemy at different depths.
                BodySlingEnemy enemy = Spawn(new Vector2(-i * 0.09f, 3f));
                BodySlingEnemy blocker = Spawn(new Vector2(4f, -3f));
                BodySlingEnemy other = Spawn(new Vector2(-i * 0.09f, -3f - 0.12f * i));
                enemy.HitByBody(Vector2.right, 44f, 0f);
                other.HitByBody(Vector2.right, 44f, 0f);
                float furthest = float.MinValue;
                for (int step = 0; step < 30; step++)
                {
                    yield return new WaitForFixedUpdate();
                    furthest = Mathf.Max(furthest, enemy.Position.x - Origin.x);
                }
                Assert.LessOrEqual(furthest, 8f - 0.025f - 0.5f + 0.01f);
                Assert.Greater(furthest, 7f, "reached the wall");
                Assert.IsTrue(blocker == null || HealthOf(blocker) < 24f, "blocker was hit");
                foreach (BodySlingEnemy e in new[] { enemy, blocker, other })
                    if (e != null)
                        Object.DestroyImmediate(e.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator HeadOn_TransfersSpeedAndDamageAsSpecified()
        {
            BodySlingEnemy attacker = Spawn(Vector2.zero);
            BodySlingEnemy target = Spawn(new Vector2(4f, 0f));
            attacker.HitByBody(Vector2.right, 16f, 0f);
            for (int i = 0; i < 50 && target.State != EnemyState.Launched; i++)
                yield return new WaitForFixedUpdate();

            float impactSpeed = SpeedAfter(16f, 3f);
            Debug.Log($"head-on at {impactSpeed:F2} (hit tier): target {target.Velocity.x:F2} (spec {impactSpeed * 0.8625f:F2}), " +
                      $"attacker {attacker.Velocity.x:F2} (spec {-impactSpeed * 0.4225f:F2})");
            Assert.AreEqual(impactSpeed * 0.75f * 1.15f, target.Velocity.x, 0.35f);
            Assert.AreEqual(-impactSpeed * (0.25f + 0.15f * 1.15f), attacker.Velocity.x, 0.35f);
            Assert.AreEqual(1, target.ChainDepth);
            Assert.AreEqual(24f - 17f, HealthOf(target), 0.001f);
            Assert.AreEqual(24f - 17f * 0.22f, HealthOf(attacker), 0.001f);
            Assert.AreEqual(1, bounces);
            Assert.AreEqual(1, gained.Count, "only the struck enemy scores");
            Assert.AreEqual(5, gained[0].amount);
            Assert.AreEqual(4f, gained[0].position.x - Origin.x, 0.3f);
        }

        [UnityTest]
        public IEnumerator Chain_StopsLaunchingAfterDepthThree()
        {
            var enemies = new BodySlingEnemy[5];
            for (int i = 0; i < enemies.Length; i++)
                enemies[i] = Spawn(new Vector2(i * 2.5f, 0f));
            enemies[0].HitByBody(Vector2.right, 30f, 0f);

            var depths = new int[enemies.Length];
            bool lastLaunched = false;
            for (int step = 0; step < 40; step++)
            {
                yield return new WaitForFixedUpdate();
                for (int i = 0; i < enemies.Length; i++)
                    if (enemies[i] != null && enemies[i].State == EnemyState.Launched)
                        depths[i] = Mathf.Max(depths[i], enemies[i].ChainDepth);
                lastLaunched |= enemies[4] != null && enemies[4].State == EnemyState.Launched;
            }

            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 0 }, depths);
            Assert.IsFalse(lastLaunched, "the fourth link launches nobody");
            Assert.IsTrue(enemies[4] == null, "a crash kills it on the spot: removed at once, no corpse flight");
            Assert.AreEqual(4, gained.Count);
            foreach ((int amount, Vector2 _) in gained)
                Assert.AreEqual(15, amount);
        }

        [UnityTest]
        public IEnumerator KilledInFlight_KeepsFlyingAndHitting_ThenDisappears()
        {
            BodySlingEnemy corpse = Spawn(Vector2.zero);
            BodySlingEnemy target = Spawn(new Vector2(4f, 0f));
            corpse.HitByBody(Vector2.right, 16f, 24f);

            Assert.AreEqual(EnemyState.Launched, corpse.State);
            Assert.AreEqual(new Color(0.08f, 0.1f, 0.35f, 1f),
                corpse.transform.Find("Visual").GetComponent<SpriteRenderer>().color);
            Assert.AreEqual(15, gained[0].amount);

            for (int i = 0; i < 50 && gained.Count < 2; i++)
                yield return new WaitForFixedUpdate();
            Assert.AreEqual(5, gained[1].amount, "the corpse still damages others");
            Assert.AreEqual(7f, HealthOf(target), 0.001f);
            Assert.IsTrue(corpse != null && corpse.State == EnemyState.Launched);

            for (int i = 0; i < 100 && corpse != null; i++)
                yield return new WaitForFixedUpdate();
            yield return null;
            Assert.IsTrue(corpse == null, "removed once it stopped");
        }

        [UnityTest]
        public IEnumerator HealthBarOnlyWhenDamaged_AndBodyIsFoundByQueriesButPushesNothing()
        {
            BodySlingEnemy enemy = Spawn(Vector2.zero);
            GameObject bar = enemy.transform.Find("HealthBar").gameObject;
            var other = new GameObject("DynamicBody") { layer = LayerMask.NameToLayer("Default") };
            created.Add(other);
            other.transform.position = Origin + new Vector2(0.3f, 0f);
            var body = other.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            other.AddComponent<CircleCollider2D>().radius = 0.5f;
            yield return Steps(5);

            Assert.IsFalse(bar.activeSelf);
            Assert.AreEqual(Origin.x + 0.3f, body.position.x, 0.001f, "walks freely through enemies");
            Collider2D found = Physics2D.OverlapPoint(enemy.Position, LayerMask.GetMask("Enemy"));
            Assert.AreSame(enemy, found.GetComponent<IBodySlingTarget>());

            enemy.HitByBody(Vector2.right, 10f, 12f);
            yield return null;
            yield return null;
            Assert.IsTrue(bar.activeSelf);
            Assert.AreEqual(0.5f, bar.GetComponent<HealthBar>().Fraction, 0.001f);
            Assert.AreEqual(5, gained[0].amount);
        }
    }
}
