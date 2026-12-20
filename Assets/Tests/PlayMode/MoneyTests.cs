using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using EnemyState = BilliardSling.BodySlingEnemy.EnemyState;

namespace BilliardSling.Tests
{
    /// <summary>
    /// Money drops, wallet and gold counter; PayoffHole.prefab; Bullseye.prefab (objects built far
    /// from the origin; the enemies don't wander).
    /// </summary>
    public class MoneyTests
    {
        private const float FrameTime = 0.02f;
        private static readonly Vector2 Origin = new Vector2(1000f, 1000f);

        private readonly List<Object> created = new List<Object>();
        private BodySlingEnemySettings stillSettings;
        private int scoreGains;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = FrameTime; // every frame advances the game by exactly this
            stillSettings = null;
            scoreGains = 0;
            ScoreEvents.ScoreGained += OnScoreGained;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            ScoreEvents.ScoreGained -= OnScoreGained;
            foreach (Object item in created)
                if (item != null)
                    Object.DestroyImmediate(item);
            created.Clear();
            foreach (BodySlingEnemy enemy in BodySlingEnemy.Active.ToArray())
                Object.DestroyImmediate(enemy.gameObject);
            foreach (MoneyDrop drop in MoneyDrop.Active.ToArray())
                Object.DestroyImmediate(drop.gameObject);
        }

        private void OnScoreGained(int amount, Vector2 position) => scoreGains++;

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

        private static MoneyDrop DropPrefab => Load<MoneyDrop>("Assets/Prefabs/MoneyDrop.prefab");

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private T Instantiate<T>(T prefab, Vector2 position) where T : Component
        {
            T instance = Object.Instantiate(prefab, position, Quaternion.identity);
            created.Add(instance.gameObject);
            return instance;
        }

        private GameObject CreatePlayer(Vector2 position)
        {
            var go = new GameObject("TestPlayer") { tag = "Player" };
            created.Add(go);
            go.transform.position = position;
            return go;
        }

        private MoneyWallet CreateWallet()
        {
            var go = new GameObject("TestWallet");
            created.Add(go);
            return go.AddComponent<MoneyWallet>();
        }

        private BoxCollider2D CreateWall(Vector2 centre, Vector2 size)
        {
            var wall = new GameObject("TestWall") { layer = LayerMask.NameToLayer("Obstacle") };
            created.Add(wall);
            wall.transform.position = centre;
            BoxCollider2D box = wall.AddComponent<BoxCollider2D>();
            box.size = size;
            Physics2D.SyncTransforms();
            return box;
        }

        private BodySlingEnemy SpawnEnemy(Vector2 position)
        {
            BodySlingEnemy enemy = Instantiate(Load<BodySlingEnemy>("Assets/Prefabs/BodySling/BodySlingEnemy.prefab"), position);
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

        private PayoffHole CreateHole(Vector2 position) =>
            Instantiate(Load<PayoffHole>("Assets/Prefabs/BodySling/PayoffHole.prefab"), position);

        /// <summary>The bullseye stood up (rotated 90 degrees): its long side faces enemies moving along x.</summary>
        private Bullseye CreateBullseye(Vector2 position)
        {
            Bullseye bullseye = Instantiate(Load<Bullseye>("Assets/Prefabs/BodySling/Bullseye.prefab"), position);
            bullseye.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            Physics2D.SyncTransforms();
            return bullseye;
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
                yield return null;
        }

        private static int DropTotal => MoneyDrop.Active.Sum(drop => drop.Value);

        // ---------- drops ----------

        [UnityTest]
        public IEnumerator Drops_SplitTheValue_SpreadEvenly_AndSettle()
        {
            CreatePlayer(Origin + new Vector2(20f, 0f));
            MoneyDrop.Spawn(DropPrefab, Origin, 20, 5);

            Assert.AreEqual(5, MoneyDrop.Active.Count);
            CollectionAssert.AreEquivalent(new[] { 16, 1, 1, 1, 1 }, MoneyDrop.Active.Select(d => d.Value));
            var angles = new List<float>();
            foreach (MoneyDrop drop in MoneyDrop.Active)
            {
                Vector2 offset = (Vector2)drop.transform.position - Origin;
                Assert.That(offset.magnitude, Is.InRange(0.286f - 1e-4f, 0.714f + 1e-4f), "start distance");
                Assert.That(drop.Velocity.magnitude, Is.InRange(0.893f - 1e-4f, 2.857f + 1e-4f), "start speed");
                Assert.Greater(Vector2.Dot(offset.normalized, drop.Velocity.normalized), 0.9999f, "moves outward");
                angles.Add(Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg);
            }
            angles.Sort();
            for (int i = 1; i < angles.Count; i++)
                Assert.AreEqual(72f, angles[i] - angles[i - 1], 0.01f, "evenly spaced");

            // Speed decays by exp(-7 t): after 1.5 s almost nothing; they stay on the floor.
            yield return Frames(75);
            Assert.AreEqual(5, MoneyDrop.Active.Count);
            foreach (MoneyDrop drop in MoneyDrop.Active)
            {
                Assert.Less(drop.Velocity.magnitude, 2.857f * Mathf.Exp(-7f * 1.49f));
                float distance = Vector2.Distance(drop.transform.position, Origin);
                Assert.Less(distance, 0.714f + 2.857f / 7f + 0.01f, "slides at most v0 / 7 further");
            }

            // Fewer money than pieces: one piece per unit.
            MoneyDrop.Spawn(DropPrefab, Origin + new Vector2(0f, 10f), 2, 5);
            Assert.AreEqual(7, MoneyDrop.Active.Count);
            Assert.AreEqual(22, DropTotal);
        }

        [UnityTest]
        public IEnumerator Drops_ArePushedOutOfWalls()
        {
            CreatePlayer(Origin + new Vector2(20f, 0f));
            BoxCollider2D wall = CreateWall(Origin + new Vector2(1f, 0f), new Vector2(1f, 6f)); // face at x = 0.5
            for (int i = 0; i < 5; i++)
                MoneyDrop.Spawn(DropPrefab, Origin + new Vector2(0.2f, 0f), 3, 3);
            yield return Frames(30);
            foreach (MoneyDrop drop in MoneyDrop.Active)
            {
                Vector2 p = drop.transform.position;
                Assert.GreaterOrEqual(Vector2.Distance(p, wall.ClosestPoint(p)), 0.25f - 1e-3f);
                Assert.Less(p.x, Origin.x + 0.5f);
            }
        }

        [UnityTest]
        public IEnumerator Drops_NeverCrossAThinWall()
        {
            CreatePlayer(Origin + new Vector2(-20f, 0f));
            CreateWall(Origin, new Vector2(0.1f, 6f)); // x = -0.05 .. 0.05
            for (int i = 0; i < 10; i++)
                MoneyDrop.Spawn(DropPrefab, Origin + new Vector2(-0.3f, 0f), 6, 6);
            yield return Frames(60);
            Assert.AreEqual(60, MoneyDrop.Active.Count);
            foreach (MoneyDrop drop in MoneyDrop.Active)
                Assert.LessOrEqual(drop.transform.position.x, Origin.x - 0.05f - 0.25f + 1e-3f);
        }

        [UnityTest]
        public IEnumerator Drops_AreCollectedWithinThePickupRadius_IntoTheWallet()
        {
            MoneyWallet wallet = CreateWallet();
            GameObject player = CreatePlayer(Origin + new Vector2(20f, 0f));
            MoneyDrop.Spawn(DropPrefab, Origin, 7, 1);
            yield return Frames(60); // settled
            MoneyDrop drop = MoneyDrop.Active[0];
            Vector2 at = drop.transform.position;
            Assert.AreEqual(2.321f, drop.PickupRadius, 1e-4f);

            player.transform.position = at + new Vector2(2.4f, 0f);
            yield return Frames(2);
            Assert.AreEqual(1, MoneyDrop.Active.Count, "outside the radius");
            Assert.AreEqual(0, wallet.Total);

            player.transform.position = at + new Vector2(0f, 2.3f);
            yield return null;
            Assert.AreEqual(0, MoneyDrop.Active.Count, "collected at once");
            Assert.AreEqual(7, wallet.Total);
            Assert.IsTrue(drop == null || !drop.gameObject.activeSelf);

            wallet.Add(5);
            Assert.AreEqual(12, wallet.Total);
        }

        [UnityTest]
        public IEnumerator GoldCounter_ShowsTheWalletTotal_HiddenWithoutWallet()
        {
            var canvas = new GameObject("TestCanvas", typeof(Canvas));
            created.Add(canvas);
            GoldCounterText counter = Object.Instantiate(Load<GoldCounterText>("Assets/Prefabs/UI/GoldCounter.prefab"), canvas.transform);
            Text text = counter.GetComponent<Text>();
            yield return null;
            Assert.IsFalse(text.enabled, "no wallet");

            MoneyWallet wallet = CreateWallet();
            wallet.Add(12);
            yield return null;
            Assert.IsTrue(text.enabled);
            Assert.AreEqual("Gold: 12", text.text);
        }

        // ---------- payoff hole ----------

        [UnityTest]
        public IEnumerator Hole_RemovesWalkingFlyingAndCorpses_AndTalliesThem_WithoutScore()
        {
            PayoffHole hole = CreateHole(Origin);
            BodySlingEnemy inside = SpawnEnemy(Origin + new Vector2(0.9f, 0f));
            BodySlingEnemy outside = SpawnEnemy(Origin + new Vector2(0f, 1.1f));
            BodySlingEnemy flying = SpawnEnemy(Origin + new Vector2(-5f, -0.3f));
            BodySlingEnemy corpse = SpawnEnemy(Origin + new Vector2(5f, -0.3f));
            yield return null;
            Assert.IsTrue(inside == null || !inside.gameObject.activeSelf);
            Assert.IsFalse(BodySlingEnemy.Active.Contains(inside));
            Assert.AreEqual(1, hole.Tally);
            Assert.IsTrue(BodySlingEnemy.Active.Contains(outside));

            flying.HitByBody(Vector2.right, 30f, 0f);
            yield return Frames(30);
            Assert.AreEqual(2, hole.Tally, "flying");
            corpse.HitByBody(Vector2.left, 30f, 100f);
            Assert.AreEqual(1, scoreGains, "the kill");
            Assert.AreEqual(EnemyState.Launched, corpse.State);
            yield return Frames(30);
            Assert.AreEqual(3, hole.Tally);
            Assert.AreEqual(1, BodySlingEnemy.Active.Count);
            Assert.AreEqual(1, scoreGains, "falling in never scores");
            Assert.AreEqual(0, MoneyDrop.Active.Count, "below the threshold");
            Assert.IsTrue(hole.IsActive);
        }

        [UnityTest]
        public IEnumerator Hole_PaysOnceAtTheThreshold_ThenLetsObjectsPass()
        {
            PayoffHole hole = CreateHole(Origin);
            for (int i = 1; i <= 4; i++)
            {
                SpawnEnemy(Origin + new Vector2(0.2f, 0f));
                yield return null;
                Assert.AreEqual(i, hole.Tally);
                Assert.AreEqual(0, MoneyDrop.Active.Count, "nothing before the threshold");
            }
            SpawnEnemy(Origin + new Vector2(0.2f, 0f));
            SpawnEnemy(Origin + new Vector2(-0.2f, 0f));
            yield return null;
            Assert.AreEqual(5, hole.Tally, "stops at the threshold");
            Assert.IsFalse(hole.IsActive);
            Assert.AreEqual(1, BodySlingEnemy.Active.Count, "the sixth stays");
            Assert.AreEqual(5, MoneyDrop.Active.Count);
            Assert.AreEqual(20, DropTotal);
            foreach (MoneyDrop drop in MoneyDrop.Active)
                Assert.Less(Vector2.Distance(drop.transform.position, Origin), 0.8f, "around the centre");
            Color closed = hole.GetComponentInChildren<SpriteRenderer>().color;
            Assert.Less(closed.a, 1f, "dimmer");

            BodySlingEnemy passing = SpawnEnemy(Origin + new Vector2(-4f, 0f));
            passing.HitByBody(Vector2.right, 30f, 0f);
            yield return Frames(30);
            Assert.IsTrue(BodySlingEnemy.Active.Contains(passing));
            Assert.AreEqual(5, hole.Tally);
            Assert.AreEqual(5, MoneyDrop.Active.Count, "paid only once");
        }

        [UnityTest]
        public IEnumerator HoleCounter_ShowsTallyOverThreshold_UpdatesAndDimsAfterPayout()
        {
            PayoffHole hole = CreateHole(Origin);
            Text text = hole.GetComponentInChildren<PayoffHoleCounterText>().GetComponent<Text>();
            Canvas canvas = text.GetComponent<Canvas>();
            Assert.AreEqual(RenderMode.WorldSpace, canvas.renderMode);
            Assert.Greater(canvas.sortingOrder, 2, "above the enemies");
            Assert.AreEqual((Vector2)Origin, (Vector2)text.transform.position, "centred on the hole");
            Assert.AreEqual("0/" + hole.Threshold, text.text);
            Color active = text.color;
            Assert.AreEqual(1f, active.a);
            for (int i = 1; i < hole.Threshold; i++)
            {
                SpawnEnemy(Origin + new Vector2(0.2f, 0f));
                yield return null;
                Assert.AreEqual(i + "/" + hole.Threshold, text.text);
                Assert.AreEqual(active, text.color);
            }
            SpawnEnemy(Origin + new Vector2(0.2f, 0f));
            yield return null;
            Assert.IsFalse(hole.IsActive);
            Assert.AreEqual(hole.Threshold + "/" + hole.Threshold, text.text, "final count");
            Assert.Less(text.color.a, active.a, "dimmed with the hole");
            SpawnEnemy(Origin + new Vector2(0.2f, 0f));
            yield return null;
            Assert.AreEqual(hole.Threshold + "/" + hole.Threshold, text.text, "stays at the final count");
        }

        [UnityTest]
        public IEnumerator HoleCounter_ScalesWithTheRadius()
        {
            PayoffHole prefab = Load<PayoffHole>("Assets/Prefabs/BodySling/PayoffHole.prefab");
            Transform prefabCounter = prefab.GetComponentInChildren<PayoffHoleCounterText>().transform;
            float scalePerRadius = prefabCounter.localScale.x / prefab.Radius;
            var inactive = new GameObject("InactiveParent");
            created.Add(inactive);
            inactive.SetActive(false);
            PayoffHole hole = Object.Instantiate(prefab, inactive.transform); // not awake yet
            created.Add(hole.gameObject);
            SetField(hole, "radius", 2f);
            hole.transform.SetParent(null);
            hole.transform.position = Origin;
            yield return null;
            Transform counter = hole.GetComponentInChildren<PayoffHoleCounterText>().transform;
            Assert.AreEqual(2f * scalePerRadius, counter.localScale.x, 1e-5f);
        }

        [UnityTest]
        public IEnumerator Hole_SpawnerRefillsTheRemovedEnemies()
        {
            var go = new GameObject("TestSpawner");
            created.Add(go);
            go.SetActive(false);
            var spawner = go.AddComponent<BodySlingEnemySpawner>();
            SetField(spawner, "enemyPrefab", Load<BodySlingEnemy>("Assets/Prefabs/BodySling/BodySlingEnemy.prefab"));
            SetField(spawner, "arenaCenter", Origin);
            go.SetActive(true);
            yield return null;
            Assert.AreEqual(20, spawner.AliveCount);

            PayoffHole hole = CreateHole(BodySlingEnemy.Active[0].Position);
            yield return null;
            Assert.GreaterOrEqual(hole.Tally, 1);
            yield return null;
            Assert.AreEqual(20 - hole.Tally, spawner.AliveCount);
            Assert.AreEqual(20 - hole.Tally, BodySlingEnemy.Active.Count);
            Object.Destroy(hole.gameObject);

            yield return Frames(25); // > one refill interval (0.38 s)
            Assert.AreEqual(20, spawner.AliveCount);
            Assert.AreEqual(20, BodySlingEnemy.Active.Count);
        }

        [UnityTest]
        public IEnumerator Hole_NeverAffectsThePlayer()
        {
            GameObject player = CreatePlayer(Origin);
            player.layer = LayerMask.NameToLayer("Enemy"); // even on the enemies' layer
            player.AddComponent<CircleCollider2D>().radius = 0.5f;
            PayoffHole hole = CreateHole(Origin);
            yield return Frames(5);
            Assert.IsTrue(player != null && player.activeSelf);
            Assert.AreEqual(0, hole.Tally);
            Assert.IsTrue(hole.IsActive);
        }

        // ---------- bullseye ----------

        [UnityTest]
        public IEnumerator Bullseye_FlyingEnemyBouncesAndPays_ThenItIsOffForTheCooldown()
        {
            Bullseye bullseye = CreateBullseye(Origin);
            Assert.AreEqual(LayerMask.NameToLayer("Obstacle"), bullseye.gameObject.layer);
            Assert.IsNull(bullseye.GetComponent<CircleCollider2D>());
            Assert.AreEqual(new Vector2(0.25f, 0.15f), bullseye.GetComponent<BoxCollider2D>().size);

            BodySlingEnemy enemy = SpawnEnemy(Origin + new Vector2(-3f, 0f));
            enemy.HitByBody(Vector2.right, 20f, 0f);
            float elapsed = 0f;
            while (bullseye.IsActive && elapsed < 1f)
            {
                yield return null;
                elapsed += FrameTime;
            }
            Assert.IsFalse(bullseye.IsActive, "hit");
            Assert.Less(enemy.Velocity.x, 0f, "bounced back");
            Assert.Less(enemy.Position.x, Origin.x - 0.5f, "never passed through");
            Assert.AreEqual(3, MoneyDrop.Active.Count);
            Assert.AreEqual(5, DropTotal);
            CollectionAssert.AreEquivalent(new[] { 3, 1, 1 }, MoneyDrop.Active.Select(d => d.Value));

            // Off: another flying hit pays nothing.
            BodySlingEnemy second = SpawnEnemy(Origin + new Vector2(3f, 0f));
            second.HitByBody(Vector2.left, 20f, 0f);
            yield return Frames(20);
            Assert.Greater(second.Position.x, Origin.x + 0.5f);
            Assert.AreEqual(3, MoneyDrop.Active.Count);

            yield return Frames(Mathf.RoundToInt(3f / FrameTime) - 20 - 3);
            Assert.IsFalse(bullseye.IsActive, "still off just before the cooldown ends");
            yield return Frames(4);
            Assert.IsTrue(bullseye.IsActive, "on again");
        }

        /// <summary>BullseyeFunnel's geometry: the bullseye embedded in a right wall (inner edge at Origin.x), its face 0.02 proud.</summary>
        [UnityTest]
        public IEnumerator Bullseye_EmbeddedInAWall_PaysOutOnTheSideTheEnemyCameFrom()
        {
            CreatePlayer(Origin + new Vector2(-20f, 0f));
            BoxCollider2D wall = CreateWall(Origin + new Vector2(0.25f, 0f), new Vector2(0.5f, 12f));
            Bullseye bullseye = CreateBullseye(Origin + new Vector2(0.02f, 0f)); // x = -0.02 .. 0.06
            SetField(bullseye, "cooldown", 0f);
            float[] heights = { 0f, 0.1f, -0.1f, 0.3f, -0.3f, 0.05f };
            int hits = 0;
            foreach (float y in heights)
            {
                BodySlingEnemy enemy = SpawnEnemy(Origin + new Vector2(-3f, y));
                enemy.HitByBody(Vector2.right, 20f, 0f);
                int before = MoneyDrop.Active.Count;
                for (int i = 0; i < 50 && MoneyDrop.Active.Count == before; i++)
                    yield return null;
                Assert.Greater(MoneyDrop.Active.Count, before, $"hit at y {y}");
                hits++;
                Object.DestroyImmediate(enemy.gameObject);
                yield return null;
            }
            yield return Frames(60);
            Assert.AreEqual(hits * 3, MoneyDrop.Active.Count);
            foreach (MoneyDrop drop in MoneyDrop.Active)
            {
                Vector2 p = drop.transform.position;
                Assert.Less(p.x, Origin.x - 0.02f, "arena side");
                Assert.GreaterOrEqual(Vector2.Distance(p, wall.ClosestPoint(p)), 0.25f - 1e-3f, "clear of the wall");
                Collider2D box = bullseye.GetComponent<BoxCollider2D>();
                Assert.GreaterOrEqual(Vector2.Distance(p, box.ClosestPoint(p)), 0.25f - 1e-3f, "clear of the bullseye");
                Assert.Less(drop.Velocity.magnitude, 0.01f);
            }
        }

        [UnityTest]
        public IEnumerator Bullseye_WalkingContactDoesNotPay()
        {
            Bullseye bullseye = CreateBullseye(Origin);
            BodySlingEnemy walker = SpawnEnemy(Origin + new Vector2(0.3f, 0f)); // overlapping its face
            yield return Frames(10);
            Assert.GreaterOrEqual(walker.Position.x - Origin.x, 0.575f - 0.01f, "pushed out (engine contact slop)");
            Assert.IsTrue(bullseye.IsActive);
            Assert.AreEqual(0, MoneyDrop.Active.Count);
        }

        [UnityTest]
        public IEnumerator Bullseye_PlayerFlightEndsOnIt_WithoutPaying()
        {
            Bullseye bullseye = CreateBullseye(Origin + new Vector2(3f, 0f));
            GameObject go = CreatePlayer(Origin);
            Rigidbody2D body = go.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            go.AddComponent<CircleCollider2D>().radius = 0.5f;
            BodySlingPlayer player = go.AddComponent<BodySlingPlayer>();
            player.SetCursorOverride(Origin);
            yield return null;

            player.Press();
            player.SetCursorOverride(Origin + new Vector2(-2.4107f, 0f));
            yield return Frames(2);
            player.Release();
            Assert.IsTrue(player.IsInFlight);
            for (int i = 0; i < 60 && player.IsInFlight; i++)
            {
                player.SetCursorOverride(player.Position);
                yield return null;
            }
            Assert.IsFalse(player.IsInFlight);
            Assert.Less(player.Position.x, Origin.x + 3f - 0.575f + 0.05f, "stopped at the bullseye");
            Assert.Greater(player.Position.x, Origin.x + 1.5f);
            Assert.IsTrue(bullseye.IsActive);
            Assert.AreEqual(0, MoneyDrop.Active.Count);
        }

        [Test]
        public void Bullseye_Size_SetsColliderAndVisualTogether()
        {
            Bullseye prefab = Load<Bullseye>("Assets/Prefabs/BodySling/Bullseye.prefab");
            Assert.AreEqual(Vector3.one, prefab.transform.localScale);
            Assert.AreEqual(new Vector2(0.25f, 0.15f), prefab.Size);
            Assert.AreEqual(new Vector3(0.25f, 0.15f, 1f), prefab.transform.Find("Visual").localScale);

            Bullseye bullseye = Instantiate(prefab, Origin);
            bullseye.Size = new Vector2(0.5f, 0.1f);
            BoxCollider2D box = bullseye.GetComponent<BoxCollider2D>();
            Assert.AreEqual(new Vector2(0.5f, 0.1f), box.size);
            Assert.AreEqual(Vector2.zero, box.offset);
            Assert.AreEqual(new Vector3(0.5f, 0.1f, 1f), bullseye.transform.Find("Visual").localScale);
            Assert.AreEqual(Vector3.one, bullseye.transform.localScale);
        }
    }
}
