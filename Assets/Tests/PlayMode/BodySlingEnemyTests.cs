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
    /// BodySlingEnemy.prefab on the 2D physics engine: launch and linear slow-down, walls, impacts
    /// (momentum, tiers, damage, score), chains and corpses (objects built far from the origin; the
    /// enemies don't wander unless a test says so). Speeds are visible (engine) speeds unless noted;
    /// HitByBody takes the reference's internal speed (visible = 0.75 x internal).
    /// </summary>
    public class BodySlingEnemyTests
    {
        private const string PrefabPath = "Assets/Prefabs/BodySling/BodySlingEnemy.prefab";
        private const float SpeedFactor = 0.75f;
        private const float Damping = 0.5f; // the prefab's Rigidbody2D linear damping
        private const float MaxLaunchDuration = 3.8f;
        /// <summary>The engine's damping per physics step: v / (1 + dt x damping).</summary>
        private const float StepRatio = 1f / (1f + FrameTime * Damping);
        private const float StopSpeed = 2.5f * SpeedFactor;
        private const float MaxHealth = 240f;
        private const float FrameTime = 0.02f; // one physics step per frame

        private static readonly Vector2 Origin = new Vector2(1000f, 1000f);
        private readonly List<Object> created = new List<Object>();
        private readonly List<(int amount, Vector2 position)> gained = new List<(int, Vector2)>();
        private BodySlingEnemySettings stillSettings;
        private int bounces;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = FrameTime;
            gained.Clear();
            bounces = 0;
            stillSettings = null;
            ScoreEvents.ScoreGained += OnScoreGained;
            BodySlingEvents.Bounced += OnBounced;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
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

        private BodySlingEnemy Spawn(Vector2 position, bool wander = false)
        {
#if UNITY_EDITOR
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<BodySlingEnemy>(PrefabPath);
            BodySlingEnemy enemy = Object.Instantiate(prefab, Origin + position, Quaternion.identity);
            created.Add(enemy.gameObject);
            if (wander)
                return enemy;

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

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
                yield return null;
        }

        // ---------- prefab ----------

        [Test]
        public void Prefab_IsADynamicBodyOnTheEngine()
        {
#if UNITY_EDITOR
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<BodySlingEnemy>(PrefabPath);
            var body = prefab.GetComponent<Rigidbody2D>();
            var circle = prefab.GetComponent<CircleCollider2D>();
            Assert.AreEqual(RigidbodyType2D.Dynamic, body.bodyType);
            Assert.AreEqual(1f, body.mass);
            Assert.AreEqual(0f, body.gravityScale);
            Assert.AreEqual(Damping, body.linearDamping, "all slowing down");
            Assert.AreEqual(RigidbodyConstraints2D.FreezeRotation, body.constraints);
            Assert.AreEqual(CollisionDetectionMode2D.Continuous, body.collisionDetectionMode);
            Assert.AreEqual(RigidbodyInterpolation2D.Interpolate, body.interpolation);
            Assert.AreEqual(0.5f, circle.radius);
            Assert.AreEqual(0.45f, circle.sharedMaterial.bounciness, 1e-5f);
            Assert.AreEqual(0f, circle.sharedMaterial.friction);
            Assert.AreEqual(LayerMask.NameToLayer("Enemy"), prefab.gameObject.layer);
            Assert.AreEqual(MaxHealth, prefab.GetComponent<Health>().MaxHealth);
#else
            Assert.Ignore("Needs the Editor to load prefabs.");
#endif
        }

        // ---------- launch ----------

        [UnityTest]
        public IEnumerator Launch_SlowsDownByDamping_EndsBelowStopSpeedOrAtMaxDuration_KeepsDrifting()
        {
            foreach (float internalSpeed in new[] { 19.286f, 43.572f })
            {
                BodySlingEnemy enemy = Spawn(Vector2.zero);
                enemy.HitByBody(Vector2.right, internalSpeed, 0f);
                float launchSpeed = internalSpeed * SpeedFactor;
                Assert.AreEqual(launchSpeed, enemy.Velocity.x, 1e-3f, "visible launch speed");

                float elapsed = 0f;
                var speeds = new List<float>();
                while (enemy.State == EnemyState.Launched && elapsed < 5f)
                {
                    yield return null;
                    elapsed += FrameTime;
                    speeds.Add(enemy.Velocity.x);
                }

                // Exponential: v(t) = v0 e^(-damping t); distance = (v0 - v) / damping.
                float expectedTime = Mathf.Min(MaxLaunchDuration, Mathf.Log(launchSpeed / StopSpeed) / -Mathf.Log(StepRatio) * FrameTime);
                float endSpeed = enemy.Velocity.x;
                float expectedDistance = (launchSpeed - endSpeed) / Damping;
                float distance = enemy.Position.x - Origin.x;
                Debug.Log($"launch {launchSpeed:F2} u/s: flight {distance:F3} (expected {expectedDistance:F3}) in {elapsed:F2} s " +
                          $"(expected {expectedTime:F3}), leaves the flight at {endSpeed:F2} u/s");
                Assert.AreEqual(expectedDistance, distance, 0.03f * expectedDistance);
                Assert.AreEqual(expectedTime, elapsed, 2f * FrameTime);
                for (int i = 1; i < speeds.Count - 1; i++)
                    Assert.AreEqual(StepRatio, speeds[i] / speeds[i - 1], 1e-3f, "damping");
                Assert.AreEqual(Origin.y, enemy.Position.y, 0.001f);
                Assert.AreEqual(EnemyState.Stagger, enemy.State);
                Assert.Greater(endSpeed, 0f, "keeps its speed after the flight");

                // Coasts (damped, no steering) until it is down to walk speed (0 here) + 0.25, then 0.45 s more.
                yield return CoastUntilWalking(enemy, 0f);
                Debug.Log($"  drifted {enemy.Position.x - Origin.x - distance:F3} more before walking");
                Object.DestroyImmediate(enemy.gameObject);
            }
        }

        /// <summary>
        /// Follows a staggered enemy until it walks: every step only damped, walking resumes 0.45 s after
        /// the speed fell to <paramref name="walkSpeed"/> + 0.25 (AI paused while fast).
        /// </summary>
        private static IEnumerator CoastUntilWalking(BodySlingEnemy enemy, float walkSpeed)
        {
            const float threshold = 0.25f;
            int slowFrames = 0;
            float speed = enemy.Velocity.magnitude;
            Vector2 last = enemy.Velocity;
            for (int i = 0; i < 1000 && enemy.State == EnemyState.Stagger; i++)
            {
                yield return null;
                if (enemy.State != EnemyState.Stagger)
                    break;
                Assert.AreEqual(speed * StepRatio, enemy.Velocity.magnitude, 0.01f, "coasts, damped");
                Assert.AreEqual(0f, Vector2.Angle(last, enemy.Velocity), 0.5f, "no steering");
                speed = enemy.Velocity.magnitude;
                last = enemy.Velocity;
                if (speed <= walkSpeed + threshold)
                    slowFrames++;
            }
            Assert.AreEqual(EnemyState.Wander, enemy.State);
            Assert.LessOrEqual(speed, walkSpeed + threshold, "walks again only at walk speed");
            Assert.AreEqual(0.45f, slowFrames * FrameTime, 1.5f * FrameTime, "then the stagger time");
        }

        [UnityTest]
        public IEnumerator CappedFlight_CoastsDownToWalkSpeed_ThenWalksOnWithoutAJump()
        {
            BodySlingEnemy enemy = Spawn(Vector2.zero, wander: true);
            enemy.HitByBody(Vector2.right, 43.572f, 0f);
            for (int i = 0; i < 300 && enemy.State == EnemyState.Launched; i++)
                yield return null;
            Assert.AreEqual(EnemyState.Stagger, enemy.State);
            Assert.Greater(enemy.Velocity.magnitude, 1.571f + 0.25f, "the 3.8 s cap ended the flight while fast");

            yield return CoastUntilWalking(enemy, 1.571f);
            Vector2 before = enemy.Velocity;
            yield return null;
            Vector2 change = enemy.Velocity - before;
            Debug.Log($"walks again: {before} -> {enemy.Velocity} (change {change.magnitude:F3})");
            Assert.LessOrEqual(change.magnitude, 0.25f, "walks on in the drift's direction, no jump");
            Assert.AreEqual(1.571f, enemy.Velocity.magnitude, 0.01f);
        }

        [UnityTest]
        public IEnumerator Walking_AtTheReferenceSpeed()
        {
            BodySlingEnemy enemy = Spawn(Vector2.zero, wander: true);
            float peak = 0f;
            for (int i = 0; i < 50; i++)
            {
                yield return null;
                peak = Mathf.Max(peak, enemy.Velocity.magnitude);
            }
            Assert.AreEqual(1.571f, peak, 0.01f);
            Assert.AreEqual(EnemyState.Wander, enemy.State);
        }

        // ---------- walls ----------

        [UnityTest]
        public IEnumerator Wall_ReflectsWithRestitution065_DamagesAndNeverScores()
        {
            CreateWall(new Vector2(4f, 0f), new Vector2(1f, 30f));
            BodySlingEnemy enemy = Spawn(Vector2.zero);
            enemy.HitByBody(new Vector2(1f, 1f), 20f, 0f);

            Vector2 before = enemy.Velocity;
            for (int i = 0; i < 50 && enemy.Velocity.x > 0f; i++)
            {
                before = enemy.Velocity;
                yield return null;
            }

            Debug.Log($"wall: {before} -> {enemy.Velocity}");
            Assert.Less(enemy.Velocity.x, 0f, "bounced");
            Assert.AreEqual(0.65f, -enemy.Velocity.x / before.x, 0.03f);
            Assert.AreEqual(1f, enemy.Velocity.y / before.y, 0.03f, "no friction");
            Assert.AreEqual(1, bounces);
            Assert.AreEqual(MaxHealth - 4f, HealthOf(enemy), 0.001f, "'hit' tier wall damage");
            Assert.IsEmpty(gained);
        }

        [UnityTest]
        public IEnumerator FastestLaunch_NeverPassesThinWallOrEnemy()
        {
            CreateWall(new Vector2(8f, 0f), new Vector2(0.05f, 10f));
            for (int i = 0; i < 8; i++)
            {
                // Different start offsets: the steps meet the wall / enemy at different depths.
                BodySlingEnemy enemy = Spawn(new Vector2(-i * 0.09f, 3f));
                BodySlingEnemy blocker = Spawn(new Vector2(4f, -3f));
                BodySlingEnemy other = Spawn(new Vector2(-i * 0.09f, -3f - 0.12f * i));
                enemy.HitByBody(Vector2.right, 44f, 0f);
                other.HitByBody(Vector2.right, 44f, 0f);
                float furthest = float.MinValue;
                float closest = float.MaxValue;
                for (int step = 0; step < 30; step++)
                {
                    yield return null;
                    furthest = Mathf.Max(furthest, enemy.Position.x - Origin.x);
                    closest = Mathf.Min(closest, Vector2.Distance(other.Position, blocker.Position));
                }
                Assert.LessOrEqual(furthest, 8f - 0.025f - 0.5f + 0.02f, "never through the wall");
                Assert.Greater(furthest, 7f, "reached the wall");
                Assert.Greater(closest, 1f - 0.03f, "never through the enemy");
                Assert.Less(HealthOf(blocker), MaxHealth, "blocker was hit");
                foreach (BodySlingEnemy e in new[] { enemy, blocker, other })
                    if (e != null)
                        Object.DestroyImmediate(e.gameObject);
            }
        }

        // ---------- impacts ----------

        [UnityTest]
        public IEnumerator HeadOn_ConservesMomentum_TierDamageAndScore()
        {
            BodySlingEnemy attacker = Spawn(Vector2.zero);
            BodySlingEnemy target = Spawn(new Vector2(4f, 0f));
            attacker.HitByBody(Vector2.right, 16f, 0f);
            float before = 0f;
            for (int i = 0; i < 50 && target.State != EnemyState.Launched; i++)
            {
                before = attacker.Velocity.x;
                yield return null;
            }

            // Visible speed at contact ~9.7: internal ~13, the 'hit' tier.
            float after = attacker.Velocity.x + target.Velocity.x;
            float restitution = (target.Velocity.x - attacker.Velocity.x) / before;
            Debug.Log($"head-on at {before:F2}: attacker {attacker.Velocity.x:F2}, target {target.Velocity.x:F2}, " +
                      $"restitution {restitution:F3}, momentum {after:F2} / {before:F2}");
            Assert.AreEqual(before, after, 0.05f * before, "momentum");
            Assert.AreEqual(0.45f, restitution, 0.05f);
            Assert.AreEqual(EnemyState.Launched, target.State);
            Assert.AreEqual(1, target.ChainDepth);
            Assert.AreEqual(MaxHealth - 17f, HealthOf(target), 0.001f);
            Assert.AreEqual(MaxHealth - 17f * 0.22f, HealthOf(attacker), 0.001f);
            Assert.AreEqual(1, bounces);
            Assert.AreEqual(1, gained.Count, "only the struck enemy scores");
            Assert.AreEqual(5, gained[0].amount);
        }

        [UnityTest]
        public IEnumerator SoftBump_StaggersTheStruckEnemy()
        {
            BodySlingEnemy attacker = Spawn(Vector2.zero);
            BodySlingEnemy target = Spawn(new Vector2(1.2f, 0f));
            attacker.HitByBody(Vector2.right, 3.2f, 0f); // visible ~2.35 at contact: bump tier, it gets < the stop speed
            for (int i = 0; i < 20 && bounces == 0; i++)
                yield return null;
            Assert.AreEqual(1, bounces);
            Assert.AreEqual(EnemyState.Stagger, target.State);
            Assert.AreEqual(MaxHealth - 5f, HealthOf(target), 0.001f);
            float speed = target.Velocity.x;
            Assert.Greater(speed, 0f, "pushed by the bump");
            Assert.Less(speed, StopSpeed);
            yield return null;
            Assert.AreEqual(speed * StepRatio, target.Velocity.x, 0.01f, "no steering: drifts, damped");
        }

        [UnityTest]
        public IEnumerator Chain_EachStruckEnemyFliesOn_OneLinkDeeper()
        {
            var enemies = new BodySlingEnemy[4];
            for (int i = 0; i < enemies.Length; i++)
                enemies[i] = Spawn(new Vector2(i * 2f, 0f));
            enemies[0].HitByBody(Vector2.right, 43.572f, 0f);

            var depths = new int[enemies.Length];
            for (int step = 0; step < 60; step++)
            {
                yield return null;
                for (int i = 0; i < enemies.Length; i++)
                    if (enemies[i] != null && enemies[i].State == EnemyState.Launched)
                        depths[i] = Mathf.Max(depths[i], enemies[i].ChainDepth);
            }
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, depths);
            Assert.GreaterOrEqual(gained.Count, 3, "every struck enemy scores (followers may hit again)");
            foreach ((int amount, Vector2 _) in gained)
                Assert.AreEqual(5, amount);
        }

        [UnityTest]
        public IEnumerator KilledInFlight_KeepsFlyingAndHitting_ThenDisappears()
        {
            BodySlingEnemy corpse = Spawn(Vector2.zero);
            BodySlingEnemy target = Spawn(new Vector2(4f, 0f));
            corpse.HitByBody(Vector2.right, 16f, MaxHealth);

            Assert.AreEqual(EnemyState.Launched, corpse.State);
            Assert.AreEqual(new Color(0.08f, 0.1f, 0.35f, 1f),
                corpse.transform.Find("Visual").GetComponent<SpriteRenderer>().color);
            Assert.AreEqual(15, gained[0].amount);

            for (int i = 0; i < 50 && gained.Count < 2; i++)
                yield return null;
            Assert.AreEqual(5, gained[1].amount, "the corpse still damages others");
            Assert.AreEqual(MaxHealth - 17f, HealthOf(target), 0.001f);

            for (int i = 0; i < 250 && corpse != null; i++)
                yield return null;
            yield return null;
            Assert.IsTrue(corpse == null, "removed once its flight ended");
        }

        [UnityTest]
        public IEnumerator HealthBarOnlyWhenDamaged_FoundByQueries_IgnoresOtherLayers()
        {
            BodySlingEnemy enemy = Spawn(Vector2.zero);
            GameObject bar = enemy.transform.Find("HealthBar").gameObject;
            var other = new GameObject("DynamicBody") { layer = LayerMask.NameToLayer("Default") };
            created.Add(other);
            other.transform.position = Origin + new Vector2(0.3f, 0f);
            var body = other.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            other.AddComponent<CircleCollider2D>().radius = 0.5f;
            yield return Frames(5);

            Assert.IsFalse(bar.activeSelf);
            Assert.AreEqual(Origin.x + 0.3f, body.position.x, 0.001f, "no contact with other layers");
            Assert.AreEqual(Origin.x, enemy.Position.x, 0.001f);
            Collider2D found = Physics2D.OverlapPoint(enemy.Position, LayerMask.GetMask("Enemy"));
            Assert.AreSame(enemy, found.GetComponent<IBodySlingTarget>());

            enemy.HitByBody(Vector2.right, 10f, MaxHealth / 2f);
            yield return null;
            Assert.IsTrue(bar.activeSelf);
            Assert.AreEqual(0.5f, bar.GetComponent<HealthBar>().Fraction, 0.001f);
            Assert.AreEqual(5, gained[0].amount);
        }
    }
}
