using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using EnemyState = BilliardSling.BodySlingEnemy.EnemyState;

namespace BilliardSling.Tests
{
    /// <summary>
    /// GluePuddle.prefab and sticky groups of BodySlingEnemy.prefab on the 2D physics engine (wandering
    /// off; one physics step per frame; objects built far from the origin). Enemies have radius 0.5, so
    /// 0.95 apart they touch. Velocities are visible (engine) speeds; HitByBody takes internal speeds.
    /// </summary>
    public class BodySlingGlueTests
    {
        private const string EnemyPath = "Assets/Prefabs/BodySling/BodySlingEnemy.prefab";
        private const string PuddlePath = "Assets/Prefabs/BodySling/GluePuddle.prefab";
        private const string PlayerPath = "Assets/Prefabs/BodySling/BodySlingPlayer.prefab";
        private const float FrameTime = 0.02f;
        private const float SpeedFactor = 0.75f;
        private const float Damping = 0.5f; // the enemy prefab's Rigidbody2D linear damping (copied to group bodies)
        /// <summary>The engine's damping per physics step: v / (1 + dt x damping).</summary>
        private const float StepRatio = 1f / (1f + FrameTime * Damping);
        private const float MaxHealth = 240f;

        private static readonly Vector2 Origin = new Vector2(1000f, 1000f);
        private readonly List<Object> created = new List<Object>();
        private readonly List<int> gained = new List<int>();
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
            foreach (MoneyDrop drop in MoneyDrop.Active.ToArray())
                Object.DestroyImmediate(drop.gameObject);
        }

        private void OnScoreGained(int amount, Vector2 position) => gained.Add(amount);
        private void OnBounced() => bounces++;

        // ---------- helpers ----------

        private static T Load<T>(string path) where T : Object
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
#else
            Assert.Ignore("Needs the Editor to load prefabs.");
            return null;
#endif
        }

        private BodySlingEnemy Spawn(Vector2 position)
        {
            BodySlingEnemy enemy = Object.Instantiate(Load<BodySlingEnemy>(EnemyPath), Origin + position, Quaternion.identity);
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
        }

        private GluePuddle SpawnPuddle(Vector2 position, float cooldown = 5f)
        {
            GluePuddle puddle = Object.Instantiate(Load<GluePuddle>(PuddlePath), Origin + position, Quaternion.identity);
            created.Add(puddle.gameObject);
            typeof(GluePuddle).GetField("cooldown", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(puddle, cooldown);
            return puddle;
        }

        private void CreateWall(Vector2 position, Vector2 size)
        {
            var wall = new GameObject("TestWall") { layer = LayerMask.NameToLayer("Obstacle") };
            created.Add(wall);
            wall.transform.position = Origin + position;
            wall.AddComponent<BoxCollider2D>().size = size;
        }

        /// <summary>Two touching enemies, the first glued with capacity <paramref name="n"/>: a resting group of 2.</summary>
        private IEnumerator Pair(Vector2 position, Vector2 offset, int n, BodySlingEnemy[] result)
        {
            result[0] = Spawn(position);
            result[0].Glue(n, 25f);
            result[1] = Spawn(position + offset);
            yield return null;
            Assert.AreSame(result[0].Group, result[1].Group, "the pair stuck");
        }

        private T Create<T>(string path, Vector2 position) where T : Component
        {
            T instance = Object.Instantiate(Load<T>(path), Origin + position, Quaternion.identity);
            created.Add(instance.gameObject);
            Physics2D.SyncTransforms();
            return instance;
        }

        private void CreateSlowWall(Vector2 position, Vector2 size)
        {
            Wall wall = Create<Wall>("Assets/Prefabs/BodySling/SlowWall.prefab", position);
            wall.Size = size;
            Physics2D.SyncTransforms();
        }

        /// <summary>A full (non-sticky) vertical pair at the origin, launched to the right by an enemy (internal 30 u/s).</summary>
        private IEnumerator LaunchedPair(BodySlingEnemy[] pair)
        {
            yield return Pair(Vector2.zero, new Vector2(0f, 0.999f), 2, pair);
            BodySlingEnemy striker = Spawn(new Vector2(-3f, 0f));
            striker.HitByBody(Vector2.right, 30f, 0f);
            for (int i = 0; i < 50 && !pair[0].Group.IsFlying; i++)
                yield return null;
            Assert.IsTrue(pair[0].Group.IsFlying);
            Object.DestroyImmediate(striker.gameObject);
        }

        private static float HealthOf(BodySlingEnemy enemy) => enemy.GetComponent<Health>().CurrentHealth;

        private static Color ColorOf(BodySlingEnemy enemy) => enemy.transform.Find("Visual").GetComponent<SpriteRenderer>().color;

        private static readonly Color EnemyColor = new Color(0.25882354f, 0.77254903f, 0.7411765f, 1f);
        private static readonly Color GlueColor = new Color(0.91f, 0.85f, 0.54f, 1f);
        private static readonly Color DeadColor = new Color(0.08f, 0.1f, 0.35f, 1f);

        private static void AssertColor(Color expected, Color actual, string message)
        {
            Assert.AreEqual(expected.r, actual.r, 0.002f, message);
            Assert.AreEqual(expected.g, actual.g, 0.002f, message);
            Assert.AreEqual(expected.b, actual.b, 0.002f, message);
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
                yield return null;
        }

        // ---------- tests ----------

        [Test]
        public void Prefab_ExposesTunablesOnRoot_WithDefaults()
        {
            GluePuddle prefab = Load<GluePuddle>(PuddlePath);
            Assert.AreEqual(3, prefab.StickCount);
            Assert.AreEqual(5f, prefab.Cooldown);
            Assert.AreEqual(25f, prefab.BurstSpeed);
            Assert.AreEqual(1f, prefab.Radius);
            Assert.AreEqual(Vector3.one, prefab.transform.localScale);
            Assert.AreEqual(new Vector3(2f, 2f, 1f), prefab.transform.Find("Visual").localScale);
        }

        [UnityTest]
        public IEnumerator Puddle_GluesWalkingAndFlyingEnemies_DisappearsAndReturnsAfterCooldown()
        {
            GluePuddle puddle = SpawnPuddle(Vector2.zero, 0.5f);
            GameObject visual = puddle.transform.Find("Visual").gameObject;
            BodySlingEnemy walker = Spawn(new Vector2(1.45f, 0f)); // edges touch (1 + 0.5 > 1.45)
            yield return null;

            Assert.IsTrue(walker.IsSticky);
            Assert.AreEqual(1, walker.Group.Count);
            Assert.AreEqual(3, walker.Group.Capacity, "alone: capacity n");
            Assert.IsFalse(puddle.IsReady);
            Assert.IsFalse(visual.activeSelf);
            Assert.AreEqual(EnemyState.Wander, walker.State, "a sticky enemy alone still behaves normally");
            AssertColor(GlueColor, ColorOf(walker), "sticky: the puddle's colour");
            Object.DestroyImmediate(walker.gameObject);

            BodySlingEnemy flyer = Spawn(new Vector2(-6f, 0.3f));
            flyer.HitByBody(Vector2.right, 30f, 0f);
            yield return Frames(10); // 0.2 s: crosses the (gone) puddle untouched
            Assert.IsNull(flyer.Group);
            Assert.IsFalse(puddle.IsReady);

            yield return Frames(Mathf.CeilToInt(0.3f / FrameTime) + 1);
            Assert.IsTrue(puddle.IsReady, "back after the cooldown");
            Assert.IsTrue(visual.activeSelf);
            Object.DestroyImmediate(flyer.gameObject);

            // A fast flyer (0.2+ units per frame) passing over it is caught.
            flyer = Spawn(new Vector2(-6f, 0.3f));
            flyer.HitByBody(Vector2.right, 38f, 0f);
            for (int i = 0; i < 30 && flyer.Group == null; i++)
                yield return null;
            Assert.IsTrue(flyer.IsSticky);
            Assert.AreEqual(EnemyState.Launched, flyer.State, "gluing doesn't stop it");
            Assert.IsFalse(puddle.IsReady);
        }

        [UnityTest]
        public IEnumerator GroupTouchingPuddle_GetsCapacityNPlusK()
        {
            var pair = new BodySlingEnemy[2];
            yield return Pair(Vector2.zero, new Vector2(0.95f, 0f), 3, pair);
            Assert.AreEqual(3, pair[0].Group.Capacity);
            Assert.AreEqual(1, pair[0].Group.PointsLeft);

            SpawnPuddle(new Vector2(0.5f, 0f));
            yield return null;
            Assert.AreEqual(3 + 2, pair[0].Group.Capacity);
            Assert.AreEqual(3, pair[0].Group.PointsLeft);
        }

        [UnityTest]
        public IEnumerator Sticking_UpToCapacity_ThenNoPointsLeftNoSticking()
        {
            var pair = new BodySlingEnemy[2];
            yield return Pair(Vector2.zero, new Vector2(0.95f, 0f), 3, pair);
            Assert.AreEqual(EnemyState.Stuck, pair[0].State, "a group is inert");
            Assert.AreEqual(EnemyState.Stuck, pair[1].State);
            Assert.AreEqual(Origin.x + 0.95f, pair[1].Position.x, 0.06f, "stuck where it touched");

            BodySlingEnemy third = Spawn(new Vector2(-0.95f, 0f));
            yield return null;
            Assert.AreSame(pair[0].Group, third.Group);
            Assert.AreEqual(3, pair[0].Group.Count);
            Assert.AreEqual(0, pair[0].Group.PointsLeft);
            Assert.IsFalse(pair[0].IsSticky);
            foreach (BodySlingEnemy member in new[] { pair[0], pair[1], third })
                AssertColor(Color.Lerp(EnemyColor, GlueColor, 0.5f), ColorOf(member), "no points left: fainter");

            BodySlingEnemy fourth = Spawn(new Vector2(0f, 0.9f));
            yield return Frames(10);
            Assert.IsNull(fourth.Group, "no points left: no sticking");
            Assert.AreEqual(3, pair[0].Group.Count);
            Assert.GreaterOrEqual(Vector2.Distance(fourth.Position, pair[0].Position), 0.95f,
                "a walker is pushed out of a stuck group");
            Assert.AreEqual(Origin.x, pair[0].Position.x, 0.06f, "the group doesn't give way");
        }

        [UnityTest]
        public IEnumerator Sticking_GoesBeyondCapacity_AndKeepsTheLargerCapacity()
        {
            var pair = new BodySlingEnemy[2];
            yield return Pair(Vector2.zero, new Vector2(0.95f, 0f), 2, pair);
            Assert.AreEqual(0, pair[0].Group.PointsLeft, "full group of 2");

            BodySlingEnemy sticky = Spawn(new Vector2(-0.95f, 0f));
            sticky.Glue(2, 25f); // 1 point left
            yield return null;
            Assert.AreSame(pair[0].Group, sticky.Group, "a sticky enemy with 1 point sticks to a full group");
            Assert.AreEqual(3, sticky.Group.Count, "over the capacity of 2");
            Assert.AreEqual(2, sticky.Group.Capacity);

            var other = new BodySlingEnemy[2];
            yield return Pair(new Vector2(0f, 5f), new Vector2(0.95f, 0f), 2, other);
            BodySlingEnemy big = Spawn(new Vector2(-0.95f, 5f));
            big.Glue(6, 25f);
            yield return null;
            Assert.AreEqual(6, big.Group.Capacity, "merged group keeps the larger capacity");
            Assert.AreEqual(3, big.Group.PointsLeft);
        }

        [UnityTest]
        public IEnumerator Group_FliesAsOneRigidBody_BouncesOffWallAndStays()
        {
            var pair = new BodySlingEnemy[2];
            // Full (it won't stick to the striker); the second member is ahead, so it alone touches the wall.
            yield return Pair(Vector2.zero, new Vector2(0.475f, 0.82f), 2, pair);
            Vector2 offset = pair[1].Position - pair[0].Position;
            CreateWall(new Vector2(2.2f, 0f), new Vector2(1f, 30f));
            BodySlingEnemy striker = Spawn(new Vector2(-3f, 0f));
            striker.HitByBody(Vector2.right, 25f, 0f);

            BodySlingEnemy.GlueGroup group = pair[0].Group;
            for (int i = 0; i < 50 && !group.IsFlying; i++)
                yield return null;
            Assert.IsTrue(group.IsFlying, "the striker launched the group");
            Assert.AreEqual(EnemyState.Launched, pair[0].State);
            Assert.AreEqual(EnemyState.Launched, pair[1].State);
            Assert.IsTrue(BodySlingEnemy.AnyLaunched);
            Assert.Less(HealthOf(pair[0]), MaxHealth, "a normal impact on the struck member");
            Assert.AreEqual(1, pair[0].ChainDepth);
            Object.DestroyImmediate(striker.gameObject); // it would be met again on the way back
            int bouncesBeforeWall = bounces;

            Vector2 before = group.Velocity;
            for (int i = 0; i < 80 && group.Velocity.x > 0f; i++)
            {
                before = group.Velocity;
                yield return null;
                Assert.AreEqual(offset.x, (pair[1].Position - pair[0].Position).x, 0.02f, "rigid");
                Assert.AreEqual(offset.y, (pair[1].Position - pair[0].Position).y, 0.02f, "rigid");
            }
            Debug.Log($"group wall: {before} -> {group.Velocity}");
            Assert.Less(group.Velocity.x, 0f, "bounced");
            Assert.AreEqual(0.65f, -group.Velocity.x / before.x, 0.05f);
            Assert.AreEqual(bouncesBeforeWall + 1, bounces);
            Assert.LessOrEqual(pair[1].Position.x, Origin.x + 2.2f - 0.5f - 0.5f + 0.02f, "never inside the wall");

            for (int i = 0; i < 200 && group.IsFlying; i++)
                yield return null;
            Assert.IsFalse(group.IsFlying);
            Vector2 restVelocity = group.Velocity;
            yield return Frames(60);
            Assert.AreEqual(EnemyState.Stuck, pair[0].State);
            Assert.AreEqual(EnemyState.Stuck, pair[1].State);
            Assert.AreEqual(restVelocity.x * Mathf.Pow(StepRatio, 60), group.Velocity.x, 0.02f, "inert: drifts on, damped");
            Assert.AreEqual(offset.y, (pair[1].Position - pair[0].Position).y, 0.02f);
        }

        [UnityTest]
        public IEnumerator MemberKilledInFlight_StaysUntilTheGroupStops_ThenTheOtherGoesOnAlone()
        {
            var pair = new BodySlingEnemy[2];
            yield return Pair(Vector2.zero, new Vector2(0f, 0.95f), 2, pair);
            pair[0].GetComponent<Health>().TakeDamage(MaxHealth - 1f); // the next impact kills it
            CreateWall(new Vector2(6f, 0f), new Vector2(1f, 30f));
            BodySlingEnemy striker = Spawn(new Vector2(-3f, 0f));
            striker.HitByBody(Vector2.right, 20f, 0f);

            BodySlingEnemy.GlueGroup group = pair[0].Group;
            bool deadInFlight = false;
            for (int i = 0; i < 300 && (group.IsFlying || !deadInFlight); i++)
            {
                yield return null;
                if (group.IsFlying && pair[0].GetComponent<Health>().IsDead)
                {
                    deadInFlight = true;
                    Assert.AreSame(group, pair[0].Group, "a corpse stays in the flying group");
                    Assert.AreEqual(EnemyState.Launched, pair[0].State);
                    AssertColor(DeadColor, ColorOf(pair[0]), "the dead colour wins over the tint");
                }
            }
            Assert.IsTrue(deadInFlight, "the impact kills the struck member; it flies on as a corpse");
            yield return null;
            Assert.IsTrue(pair[0] == null, "removed once the group stopped");
            Assert.AreEqual(1, pair[1].Group.Count, "the survivor keeps a group of 1 (and its capacity)");
            Assert.AreEqual(2, pair[1].Group.Capacity);
            Assert.AreNotEqual(EnemyState.Stuck, pair[1].State, "alone again: behaves normally");
            Assert.AreEqual(2, BodySlingEnemy.Active.Count, "the survivor and the striker");
            AssertColor(GlueColor, ColorOf(pair[1]), "alone with a point left: sticky again");
        }

        [UnityTest]
        public IEnumerator GroupOf2HitByAnEnemy_ConservesMomentum()
        {
            var pair = new BodySlingEnemy[2];
            yield return Pair(new Vector2(4f, 0f), new Vector2(0f, 0.999f), 2, pair); // full: no sticking
            Assert.AreEqual(2f, pair[0].Mass);
            BodySlingEnemy attacker = Spawn(new Vector2(0f, 0.5f)); // head-on at the pair's centre
            Assert.AreEqual(1f, attacker.Mass);
            attacker.HitByBody(Vector2.right, 16f, 0f);
            BodySlingEnemy.GlueGroup group = pair[0].Group;
            float before = 0f;
            for (int i = 0; i < 50 && pair[0].Velocity.x < 0.5f; i++)
            {
                before = attacker.Velocity.x;
                yield return null;
            }

            float momentum = attacker.Velocity.x + 2f * group.Velocity.x;
            float restitution = (group.Velocity.x - attacker.Velocity.x) / before;
            Debug.Log($"group of 2 struck at {before:F2}: group {group.Velocity.x:F2}, attacker {attacker.Velocity.x:F2}, " +
                      $"momentum {momentum:F2} / {before:F2}, restitution {restitution:F3}");
            Assert.IsTrue(group.IsFlying);
            Assert.AreEqual(before, momentum, 0.05f * before, "momentum");
            Assert.AreEqual(0.45f, restitution, 0.06f);
            Assert.AreEqual(0f, group.Velocity.y, 0.1f);
            Assert.AreEqual(17f + 17f * 1.15f, 2f * MaxHealth - HealthOf(pair[0]) - HealthOf(pair[1]), 0.001f,
                "a 'hit' on each member it touched (the second with the multi-hit bonus)");
        }

        [UnityTest]
        public IEnumerator StickDuringFlight_ConservesMomentum_NoDamage_FliesOn()
        {
            BodySlingEnemy flyer = Spawn(Vector2.zero);
            BodySlingEnemy sticky = Spawn(new Vector2(4f, 0f));
            sticky.Glue(3, 25f);
            flyer.HitByBody(Vector2.right, 30f, 0f);
            float before = 0f;
            for (int i = 0; i < 50 && flyer.Group == null; i++)
            {
                before = flyer.Velocity.x;
                yield return null;
            }

            BodySlingEnemy.GlueGroup group = sticky.Group;
            Assert.AreSame(group, flyer.Group);
            Debug.Log($"stick at {before:F2}: group velocity {group.Velocity} (half: {before / 2f:F2})");
            Assert.IsTrue(group.IsFlying);
            Assert.AreEqual(before / 2f, group.Velocity.x, 0.05f * before / 2f, "total momentum over the total mass");
            Assert.AreEqual(0f, group.Velocity.y, 0.001f);
            Assert.AreEqual(group.Velocity.x, flyer.Velocity.x, 0.01f);
            Assert.AreEqual(group.Velocity.x, sticky.Velocity.x, 0.01f);
            Assert.AreEqual(MaxHealth, HealthOf(flyer));
            Assert.AreEqual(MaxHealth, HealthOf(sticky));
            Assert.AreEqual(1, bounces, "one Bounced event");
            Assert.IsEmpty(gained);
            Assert.AreEqual(1, group.PointsLeft);

            // It flies on, losing only the linear slow-down.
            float speed = group.Velocity.x;
            yield return Frames(10);
            Assert.IsTrue(group.IsFlying);
            Assert.AreEqual(speed * Mathf.Pow(StepRatio, 10), group.Velocity.x, 0.05f, "damped");
            Assert.AreEqual(0.999f, Vector2.Distance(flyer.Position, sticky.Position), 0.05f, "stuck together");
        }

        [UnityTest]
        public IEnumerator GroupOf2StrikingAnEnemy_ConservesMomentum()
        {
            BodySlingEnemy flyer = Spawn(Vector2.zero);
            BodySlingEnemy sticky = Spawn(new Vector2(3f, 0f));
            sticky.Glue(2, 25f); // the pair it forms is full, so it strikes instead of sticking
            BodySlingEnemy target = Spawn(new Vector2(6.5f, 0f));
            flyer.HitByBody(Vector2.right, 40f, 0f);

            float groupBefore = 0f;
            for (int i = 0; i < 80 && target.State != EnemyState.Launched; i++)
            {
                if (sticky.Group != null && sticky.Group.IsFlying)
                    groupBefore = sticky.Group.Velocity.x;
                yield return null;
            }
            BodySlingEnemy.GlueGroup group = sticky.Group;
            Assert.AreEqual(2, group.Count);
            Assert.AreEqual(EnemyState.Launched, target.State);

            float groupAfter = group.Count == 2 ? group.Velocity.x : 0f;
            float momentum = 2f * groupAfter + target.Velocity.x;
            Debug.Log($"group of 2 striking at {groupBefore:F2}: target {target.Velocity.x:F2}, group {groupAfter:F2}, " +
                      $"momentum {momentum:F2} / {2f * groupBefore:F2}");
            Assert.AreEqual(2f * groupBefore, momentum, 0.05f * 2f * groupBefore, "momentum");
            Assert.AreEqual(1.45f * 2f / 3f * groupBefore, target.Velocity.x, 0.08f * groupBefore, "(1 + e)·m1/(m1 + m2)");
            Assert.Greater(groupAfter, 0f, "the heavier striker doesn't bounce back");
        }

        [UnityTest]
        public IEnumerator BodyHit_BurstsGroupRadially_AndClearsStickiness()
        {
            var pair = new BodySlingEnemy[2];
            yield return Pair(Vector2.zero, new Vector2(0.95f, 0f), 4, pair);
            BodySlingEnemy third = Spawn(new Vector2(0.475f, 0.82f));
            yield return null;
            BodySlingEnemy[] members = { pair[0], pair[1], third };
            Assert.AreEqual(3, pair[0].Group.Count);
            Vector2 center = pair[0].Group.Center;

            pair[1].HitByBody(Vector2.up, 40f, 7f);
            foreach (BodySlingEnemy member in members)
            {
                Assert.IsNull(member.Group);
                Assert.IsFalse(member.IsSticky);
                Assert.AreEqual(EnemyState.Launched, member.State);
                Assert.AreEqual(25f * SpeedFactor, member.Velocity.magnitude, 0.001f, "burst speed (visible)");
                Vector2 outward = (member.Position - center).normalized;
                Assert.AreEqual(1f, Vector2.Dot(outward, member.Velocity.normalized), 0.0001f, "radially out");
                AssertColor(EnemyColor, ColorOf(member), "own colour again");
            }
            Assert.AreEqual(MaxHealth - 7f, HealthOf(pair[1]), 0.001f, "the hit member takes the body damage");
            Assert.AreEqual(MaxHealth, HealthOf(pair[0]));
            CollectionAssert.AreEqual(new[] { 5 }, gained);

            yield return Frames(5);
            foreach (BodySlingEnemy member in members)
                Assert.IsNull(member.Group, "flying apart, nothing sticks");
        }

        [UnityTest]
        public IEnumerator BodyHit_OnStickyEnemyAlone_LaunchesNormallyAndClearsStickiness()
        {
            BodySlingEnemy enemy = Spawn(Vector2.zero);
            enemy.Glue(3, 25f);
            yield return null;
            enemy.HitByBody(Vector2.right, 20f, 0f);
            Assert.IsNull(enemy.Group);
            Assert.AreEqual(new Vector2(20f * SpeedFactor, 0f), enemy.Velocity);
        }

        [UnityTest]
        public IEnumerator SlowWall_PushesAnInertGroupOutAsOneBody()
        {
            var pair = new BodySlingEnemy[2];
            yield return Pair(Vector2.zero, new Vector2(0.999f, 0f), 2, pair);
            Vector2 offset = pair[1].Position - pair[0].Position;
            CreateSlowWall(new Vector2(1.6f, 0f), new Vector2(0.5f, 4f)); // left face at 1.35: overlaps the right member
            yield return Frames(5);
            Assert.AreEqual(EnemyState.Stuck, pair[1].State);
            Assert.LessOrEqual(pair[1].Position.x, Origin.x + 1.35f - 0.5f + 0.02f, "blocked like a walking enemy");
            Assert.AreEqual(offset.x, (pair[1].Position - pair[0].Position).x, 0.02f, "moved as one");
        }

        [UnityTest]
        public IEnumerator SlowWall_LetsAFlyingGroupThrough()
        {
            CreateSlowWall(new Vector2(1.5f, 0.5f), new Vector2(0.2f, 4f));
            var pair = new BodySlingEnemy[2];
            yield return LaunchedPair(pair);
            BodySlingEnemy.GlueGroup group = pair[0].Group;
            for (int i = 0; i < 200 && group.IsFlying; i++)
                yield return null;
            yield return Frames(5);
            Assert.Greater(pair[0].Position.x, Origin.x + 1.6f + 0.5f, "passed through and stopped beyond it");
            Assert.AreEqual(EnemyState.Stuck, pair[0].State);
        }

        [UnityTest]
        public IEnumerator Bullseye_PaysWhenAFlyingGroupMemberHitsIt()
        {
            Bullseye bullseye = Create<Bullseye>("Assets/Prefabs/BodySling/Bullseye.prefab", new Vector2(2.6f, 0f));
            var pair = new BodySlingEnemy[2];
            yield return LaunchedPair(pair);
            for (int i = 0; i < 100 && bullseye.IsActive; i++)
                yield return null;
            Assert.IsFalse(bullseye.IsActive, "hit by the group's lower member");
            Assert.AreEqual(5, MoneyDrop.Active.Sum(drop => drop.Value));
            Assert.Less(pair[0].Position.x, Origin.x + 2.6f - 0.125f - 0.5f + 0.01f, "the group bounced off it");
        }

        [UnityTest]
        public IEnumerator PayoffHole_SwallowsOneMember_TheRestOfTheGroupStaysConsistent()
        {
            var pair = new BodySlingEnemy[2];
            yield return Pair(Vector2.zero, new Vector2(0.999f, 0f), 3, pair);
            BodySlingEnemy third = Spawn(new Vector2(-0.999f, 0f));
            yield return null;
            BodySlingEnemy.GlueGroup group = pair[0].Group;
            Assert.AreEqual(3, group.Count);

            PayoffHole hole = Create<PayoffHole>("Assets/Prefabs/BodySling/PayoffHole.prefab", Vector2.zero);
            hole.transform.position = pair[1].Position + new Vector2(hole.Radius - 0.3f, 0f); // only the right member's centre is inside
            yield return Frames(3);

            Assert.IsTrue(pair[1] == null, "swallowed");
            Assert.AreEqual(1, hole.Tally);
            Assert.AreEqual(2, group.Count);
            Assert.AreSame(group, pair[0].Group);
            Assert.AreSame(group, third.Group);
            Assert.AreEqual(EnemyState.Stuck, pair[0].State);
            Assert.AreEqual(EnemyState.Stuck, third.State);
            Assert.AreEqual(1, group.PointsLeft, "a point freed");
            Assert.AreEqual(2, BodySlingEnemy.Active.Count);
        }

        [UnityTest]
        public IEnumerator Player_NeverTriggersThePuddle()
        {
            GluePuddle puddle = SpawnPuddle(Vector2.zero);
            Spawn(new Vector2(0f, 8f)); // keeps the enemy simulation (and the puddle check) running
            Vector2 start = new Vector2(-3f, 0f); // a full-power flight from 5.5 lands ~6.2 further
            BodySlingPlayer player = Object.Instantiate(Load<BodySlingPlayer>(PlayerPath), Origin + start, Quaternion.identity);
            created.Add(player.gameObject);
            player.SetCursorOverride(Origin + start);
            yield return Frames(3);

            Assert.IsTrue(puddle.IsReady);
            player.Press();
            player.SetCursorOverride(Origin + start + new Vector2(-2.5f, 0f));
            yield return Frames(2);
            player.Release();
            bool crossed = false;
            for (int i = 0; i < 60; i++)
            {
                player.SetCursorOverride(player.Position);
                yield return null;
                crossed |= Mathf.Abs(player.Position.x - Origin.x) < 1f;
                Assert.IsTrue(puddle.IsReady, "the player doesn't glue");
            }
            Assert.IsTrue(crossed, "the player flew over the puddle");
            Assert.IsTrue(puddle.transform.Find("Visual").gameObject.activeSelf);
        }

        // ---------- sliding (a group carries its momentum like a single enemy; damping slows both) ----------

        private const float StopSpeed = 2.5f * SpeedFactor; // visible

        /// <summary>A full vertical line of <paramref name="count"/> resting members (count 1: a single, unglued enemy).</summary>
        private IEnumerator Line(int count, Vector2 position, List<BodySlingEnemy> line)
        {
            for (int i = 0; i < count; i++)
                line.Add(Spawn(position + new Vector2(0f, 0.999f * i)));
            if (count > 1)
                line[0].Glue(count, 25f);
            yield return Frames(5);
            if (count > 1)
            {
                Assert.AreEqual(count, line[0].Group.Count);
                Assert.AreEqual(EnemyState.Stuck, line[0].State);
                Assert.AreEqual(0f, line[0].Velocity.magnitude, 0.001f, "inert: no walking");
            }
        }

        private static bool Moving(BodySlingEnemy enemy) =>
            enemy.Group != null && enemy.Group.IsRigid ? enemy.Group.IsFlying : enemy.State == EnemyState.Launched;

        /// <summary>Follows the flight of <paramref name="enemy"/> (alone or its group) until it ends: distance, seconds, end speed.</summary>
        private static IEnumerator Slide(BodySlingEnemy enemy, float[] result)
        {
            Vector2 start = enemy.Position;
            float time = 0f;
            for (int i = 0; i < 400 && (i == 0 || Moving(enemy)); i++)
            {
                yield return null;
                time += FrameTime;
            }
            Assert.IsFalse(Moving(enemy), "the flight ended");
            result[0] = Vector2.Distance(start, enemy.Position);
            result[1] = time;
            result[2] = enemy.Velocity.magnitude;
        }

        /// <summary>Distance of the damped slide from <paramref name="speed"/> down to <paramref name="end"/>.</summary>
        private static float SlideDistance(float speed, float end) => (speed - end) / Damping;

        /// <summary>Seconds of the damped slide from <paramref name="speed"/> down to <paramref name="end"/>.</summary>
        private static float SlideTime(float speed, float end) => Mathf.Log(speed / end) / -Mathf.Log(StepRatio) * FrameTime;

        /// <summary>Speeds read over <paramref name="frames"/> frames: each is the last one x the damping ratio.</summary>
        private static IEnumerator AssertDamped(BodySlingEnemy enemy, int frames, string message)
        {
            float speed = enemy.Velocity.magnitude;
            for (int i = 0; i < frames; i++)
            {
                yield return null;
                Assert.AreEqual(speed * StepRatio, enemy.Velocity.magnitude, 0.01f, message);
                speed = enemy.Velocity.magnitude;
            }
        }

        [UnityTest]
        public IEnumerator GroupsOf2And3_GivenASpeed_SlideTheSameDistanceAndTimeAsOneEnemy()
        {
            const float speed = 10f; // visible; reaches the stop speed before maxLaunchDuration
            var reference = new float[3];
            var single = new List<BodySlingEnemy>();
            yield return Line(1, Vector2.zero, single);
            single[0].HitByBody(Vector2.right, speed / SpeedFactor, 0f);
            yield return Slide(single[0], reference);
            Debug.Log($"single from {speed}: {reference[0]:F2} in {reference[1]:F2} s");
            Assert.AreEqual(SlideDistance(speed, reference[2]), reference[0], 0.03f * reference[0], "damped");
            Assert.AreEqual(SlideTime(speed, StopSpeed), reference[1], 2f * FrameTime);

            for (int count = 2; count <= 3; count++)
            {
                var line = new List<BodySlingEnemy>();
                yield return Line(count, new Vector2(0f, 10f * count), line);
                Assert.AreEqual(count, line[0].Mass);
                Assert.AreEqual(Damping, line[0].Group.Body.linearDamping, "the members' damping");
                line[0].Group.Body.linearVelocity = Vector2.right * speed;
                var slide = new float[3];
                yield return Slide(line[0], slide);
                Debug.Log($"group of {count} from {speed}: {slide[0]:F2} in {slide[1]:F2} s");
                Assert.AreEqual(reference[0], slide[0], 0.03f * reference[0], $"group of {count}: distance");
                Assert.AreEqual(reference[1], slide[1], 0.03f * reference[1] + FrameTime, $"group of {count}: time");
                Assert.AreEqual(EnemyState.Stuck, line[0].State, "rests (inert)");
                Assert.Greater(slide[2], 0f, "keeps its speed after the flight");
                yield return AssertDamped(line[0], 30, "inert: drifts on, damped, no walking");
            }
        }

        [UnityTest]
        public IEnumerator GroupHitByAFlyingEnemy_MovesOffWithTheMomentumSpeed_ThenSlidesDamped()
        {
            var line = new List<BodySlingEnemy>();
            yield return Line(2, new Vector2(4f, 0f), line); // full: no sticking
            BodySlingEnemy attacker = Spawn(new Vector2(0f, 0.4995f)); // head-on at the pair's centre
            attacker.HitByBody(Vector2.right, 20f, 0f);
            BodySlingEnemy.GlueGroup group = line[0].Group;
            float before = 0f;
            for (int i = 0; i < 50 && !group.IsFlying; i++)
            {
                before = attacker.Velocity.x;
                yield return null;
            }
            Assert.IsTrue(group.IsFlying);
            float speed = group.Velocity.x;
            Assert.AreEqual(1.45f / 3f * before, speed, 0.05f * speed, "(1 + e)·m1/(m1 + m2)");
            Object.DestroyImmediate(attacker.gameObject); // it follows behind and would be met again

            yield return AssertDamped(line[0], 10, "damped");
            var slide = new float[3];
            float now = group.Velocity.x;
            yield return Slide(line[0], slide);
            Debug.Log($"struck group of 2 at {speed:F2}: then slid {slide[0]:F2} from {now:F2} in {slide[1]:F2} s");
            Assert.AreEqual(SlideDistance(now, slide[2]), slide[0], 0.05f * slide[0]);
        }

        [UnityTest]
        public IEnumerator StickInFlight_TheGroupSlidesOnAtTheSharedSpeed()
        {
            BodySlingEnemy flyer = Spawn(Vector2.zero);
            BodySlingEnemy sticky = Spawn(new Vector2(4f, 0f));
            sticky.Glue(2, 25f); // full once stuck
            flyer.HitByBody(Vector2.right, 20f, 0f);
            for (int i = 0; i < 50 && flyer.Group == null; i++)
                yield return null;
            BodySlingEnemy.GlueGroup group = sticky.Group;
            Assert.AreSame(group, flyer.Group);
            Assert.IsTrue(group.IsFlying);
            float speed = group.Velocity.x;
            var slide = new float[3];
            yield return Slide(sticky, slide);
            Debug.Log($"stuck in flight at {speed:F2}: slid {slide[0]:F2} in {slide[1]:F2} s");
            Assert.AreEqual(SlideDistance(speed, slide[2]), slide[0], 0.05f * slide[0]);
            Assert.AreEqual(SlideTime(speed, StopSpeed), slide[1], 0.05f * slide[1] + FrameTime);
        }

        [UnityTest]
        public IEnumerator GroupOf3_SlidingIntoAWall_BouncesWithWallBounce()
        {
            var line = new List<BodySlingEnemy>();
            yield return Line(3, Vector2.zero, line);
            CreateWall(new Vector2(3f, 1f), new Vector2(1f, 30f));
            BodySlingEnemy.GlueGroup group = line[0].Group;
            group.Body.linearVelocity = Vector2.right * 15f;
            Vector2 before = group.Velocity;
            for (int i = 0; i < 40 && group.Velocity.x > 0f; i++)
            {
                before = group.Velocity;
                yield return null;
            }
            Debug.Log($"group of 3 wall: {before} -> {group.Velocity}");
            Assert.Less(group.Velocity.x, 0f, "bounced");
            Assert.AreEqual(0.65f, -group.Velocity.x / before.x, 0.05f);
            Assert.IsTrue(group.IsFlying, "slides on after the bounce");
        }

        /// <summary>A walking enemy (reference walking speed) heading for a point far to the right.</summary>
        private BodySlingEnemy Walker(Vector2 position)
        {
            BodySlingEnemy walker = Spawn(position);
            FieldInfo settingsField = typeof(BodySlingEnemy).GetField("settings", BindingFlags.NonPublic | BindingFlags.Instance);
            var walking = Object.Instantiate(stillSettings);
            walking.wanderSpeed = 1.571f;
            walking.wanderInterval = new Vector2(100f, 100f);
            created.Add(walking);
            settingsField.SetValue(walker, walking);
            typeof(BodySlingEnemy).GetField("wanderPoint", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(walker, Origin + position + new Vector2(50f, 0f));
            typeof(BodySlingEnemy).GetField("wanderTimer", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(walker, 100f);
            return walker;
        }

        [UnityTest]
        public IEnumerator PushedByAWalker_GroupsAndAStandingEnemy_GlideOnDampedWhenThePushEnds()
        {
            for (int count = 1; count <= 3; count++)
            {
                var line = new List<BodySlingEnemy>();
                Vector2 at = new Vector2(0f, 10f * count);
                yield return Line(count, at, line);
                if (count == 1) // a single standing (staggered, not walking) enemy
                    typeof(BodySlingEnemy).GetMethod("Stagger", BindingFlags.NonPublic | BindingFlags.Instance)
                        .Invoke(line[0], new object[] { 100f });
                BodySlingEnemy walker = Walker(at + new Vector2(-1.2f, 0f));
                yield return Frames(60);
                float pushed = line[0].Velocity.x;
                Assert.Greater(pushed, 0.5f, "pushed along");
                Object.DestroyImmediate(walker.gameObject); // the push ends

                Vector2 start = line[0].Position;
                yield return AssertDamped(line[0], 100, "glides on, damped");
                float glide = line[0].Position.x - start.x;
                float expected = (pushed - line[0].Velocity.x) / Damping;
                Debug.Log($"{(count == 1 ? "standing enemy" : $"group of {count}")} pushed at {pushed:F2}: " +
                          $"glided {glide:F2} in 2 s (to {line[0].Velocity.x:F2}; all the way: {pushed / Damping:F2})");
                Assert.AreEqual(expected, glide, 0.03f * expected);
                if (count > 1)
                    Assert.AreEqual(EnemyState.Stuck, line[0].State, "inert");
            }
        }

        [UnityTest]
        public IEnumerator GroupGivenASlowSpeed_GlidesDamped_WithoutFlying()
        {
            var line = new List<BodySlingEnemy>();
            yield return Line(2, Vector2.zero, line);
            line[0].Group.Body.linearVelocity = Vector2.right * 1.5f;
            Vector2 start = line[0].Position;
            yield return AssertDamped(line[0], 100, "damped");
            Assert.IsFalse(line[0].Group.IsFlying, "slower than the stop speed: never flies");
            float glide = line[0].Position.x - start.x;
            Assert.AreEqual((1.5f - line[0].Velocity.x) / Damping, glide, 0.03f * glide);
        }
}
}
