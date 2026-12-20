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
    /// Wall.prefab and SlowWall.prefab with BodySlingEnemy.prefab and BodySlingPlayer.prefab (objects built
    /// far from the origin; a fixed time per frame through <c>Time.captureDeltaTime</c>, reset in TearDown).
    /// </summary>
    public class BodySlingWallTests
    {
        private const string EnemyPath = "Assets/Prefabs/BodySling/BodySlingEnemy.prefab";
        private const string PlayerPath = "Assets/Prefabs/BodySling/BodySlingPlayer.prefab";
        private const string WallPath = "Assets/Prefabs/BodySling/Wall.prefab";
        private const string SlowWallPath = "Assets/Prefabs/BodySling/SlowWall.prefab";
        private const float FrameTime = 0.02f;
        private const float MaxDrag = 2.4107f;

        private static readonly Vector2 Origin = new Vector2(1000f, 1000f);
        private readonly List<Object> created = new List<Object>();
        private int bounces;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = FrameTime;
            bounces = 0;
            BodySlingEvents.Bounced += OnBounced;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            BodySlingEvents.Bounced -= OnBounced;
            foreach (Object item in created)
                if (item != null)
                    Object.DestroyImmediate(item);
            created.Clear();
        }

        private void OnBounced() => bounces++;

        // ---------- helpers ----------

        private T Load<T>(string path) where T : Object
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
#else
            Assert.Ignore("Needs the Editor to load prefabs.");
            return null;
#endif
        }

        private Wall CreateWall(string path, Vector2 offset, Vector2 size)
        {
            Wall wall = Object.Instantiate(Load<Wall>(path), Origin + offset, Quaternion.identity);
            created.Add(wall.gameObject);
            wall.Size = size;
            Physics2D.SyncTransforms();
            return wall;
        }

        /// <summary>An enemy of the prefab with its own copy of the settings; wanderSpeed 0 keeps it still.</summary>
        private BodySlingEnemy SpawnEnemy(Vector2 offset, bool wanders)
        {
            BodySlingEnemy enemy = Object.Instantiate(Load<BodySlingEnemy>(EnemyPath), Origin + offset, Quaternion.identity);
            created.Add(enemy.gameObject);
            FieldInfo field = typeof(BodySlingEnemy).GetField("settings", BindingFlags.NonPublic | BindingFlags.Instance);
            var settings = Object.Instantiate((BodySlingEnemySettings)field.GetValue(enemy));
            created.Add(settings);
            if (!wanders)
                settings.wanderSpeed = 0f;
            field.SetValue(enemy, settings);
            return enemy;
        }

        private BodySlingPlayer SpawnPlayer()
        {
            BodySlingPlayer player = Object.Instantiate(Load<BodySlingPlayer>(PlayerPath), Origin, Quaternion.identity);
            created.Add(player.gameObject);
            player.SetCursorOverride(Origin);
            return player;
        }

        private static float HealthOf(BodySlingEnemy enemy) => enemy.GetComponent<Health>().CurrentHealth;

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
                yield return null;
        }

        // ---------- prefabs ----------

        [Test]
        public void Prefabs_LayerMaterialAndSizeField()
        {
            Wall wall = Load<Wall>(WallPath);
            Wall slow = Load<Wall>(SlowWallPath);
            Assert.AreEqual(LayerMask.NameToLayer("Obstacle"), wall.gameObject.layer);
            Assert.AreEqual(LayerMask.NameToLayer("SlowWall"), slow.gameObject.layer);
            Assert.AreNotEqual(-1, slow.gameObject.layer, "SlowWall layer missing");
            Assert.AreEqual("Bouncy", wall.GetComponent<BoxCollider2D>().sharedMaterial.name);

            Wall instance = CreateWall(WallPath, Vector2.zero, new Vector2(3f, 0.5f));
            Assert.AreEqual(Vector3.one, instance.transform.localScale);
            Assert.AreEqual(new Vector2(3f, 0.5f), instance.GetComponent<BoxCollider2D>().size);
            Assert.AreEqual(new Vector3(3f, 0.5f, 1f), instance.transform.Find("Visual").localScale);
        }

        // ---------- enemies ----------

        [UnityTest]
        public IEnumerator WalkingEnemy_IsStoppedBySlowWalls()
        {
            // A 3 x 3 pen of slow walls; wander points are 2 to 5.5 away, so the enemy keeps walking into them.
            CreateWall(SlowWallPath, new Vector2(-1.75f, 0f), new Vector2(0.5f, 4f));
            CreateWall(SlowWallPath, new Vector2(1.75f, 0f), new Vector2(0.5f, 4f));
            CreateWall(SlowWallPath, new Vector2(0f, -1.75f), new Vector2(4f, 0.5f));
            CreateWall(SlowWallPath, new Vector2(0f, 1.75f), new Vector2(4f, 0.5f));
            BodySlingEnemy enemy = SpawnEnemy(Vector2.zero, true);

            float furthest = 0f;
            for (int i = 0; i < 400; i++) // 8 s
            {
                yield return null;
                Assert.AreEqual(EnemyState.Wander, enemy.State);
                Vector2 offset = enemy.Position - Origin;
                furthest = Mathf.Max(furthest, Mathf.Abs(offset.x), Mathf.Abs(offset.y));
            }
            Assert.LessOrEqual(furthest, 1.5f - 0.5f + 0.02f, "left the pen");
            Assert.Greater(furthest, 0.9f, "never reached a wall");
        }

        [UnityTest]
        public IEnumerator LaunchedEnemy_PassesThroughSlowWall()
        {
            CreateWall(SlowWallPath, new Vector2(4f, 0f), new Vector2(1f, 30f));
            BodySlingEnemy enemy = SpawnEnemy(Vector2.zero, false);
            enemy.HitByBody(Vector2.right, 20f, 0f);
            for (int i = 0; i < 200 && enemy.State == EnemyState.Launched; i++)
                yield return null;

            // About the distance with no wall: damping 0.5 from 15 u/s down to the speed it has at the end.
            float expected = (20f * 0.75f - enemy.Velocity.x) / 0.5f;
            Assert.AreEqual(expected, enemy.Position.x - Origin.x, 0.03f * expected);
            Assert.AreEqual(0, bounces);
            Assert.AreEqual(240f, HealthOf(enemy), 0.001f);

            for (int i = 0; i < 1000 && enemy.State != EnemyState.Wander; i++)
                yield return null; // coasting, then the stagger, then walking again, past the wall
            Assert.AreEqual(EnemyState.Wander, enemy.State);
            Assert.GreaterOrEqual(enemy.Position.x - Origin.x, expected, "past the wall, not pushed back");
        }

        [UnityTest]
        public IEnumerator Wall_BouncesLaunchedEnemyLikeTheArenaWalls()
        {
            CreateWall(WallPath, new Vector2(4f, 0f), new Vector2(1f, 30f));
            BodySlingEnemy enemy = SpawnEnemy(Vector2.zero, false);
            enemy.HitByBody(new Vector2(1f, 1f), 20f, 0f);

            Vector2 before = enemy.Velocity;
            for (int i = 0; i < 50 && enemy.Velocity.x > 0f; i++)
            {
                before = enemy.Velocity;
                yield return null;
            }

            Assert.Less(enemy.Velocity.x, 0f, "bounced");
            Assert.AreEqual(0.65f, -enemy.Velocity.x / before.x, 0.03f);
            Assert.AreEqual(1f, enemy.Velocity.y / before.y, 0.03f);
            Assert.AreEqual(1, bounces);
            Assert.AreEqual(240f - 4f, HealthOf(enemy), 0.001f, "'hit' tier wall damage");
        }

        // ---------- player ----------

        [UnityTest]
        public IEnumerator SlowWall_BlocksWalkingPlayer()
        {
            CreateWall(SlowWallPath, new Vector2(2f, 0f), new Vector2(0.5f, 10f));
            BodySlingPlayer player = SpawnPlayer();
            player.SetCursorOverride(Origin + new Vector2(6f, 0f));
            yield return Frames(60);
            Assert.AreEqual(2f - 0.25f - 0.5f, player.Position.x - Origin.x, 0.02f);
        }

        [UnityTest]
        public IEnumerator SlowWall_BlocksDraggingPlayer()
        {
            // Near face 1.5 to the left: the body can be pulled back by 1.0.
            CreateWall(SlowWallPath, new Vector2(-1.55f, 0f), new Vector2(0.1f, 10f));
            BodySlingPlayer player = SpawnPlayer();
            yield return null;
            player.Press();
            Assert.IsTrue(player.IsDragging);
            player.SetCursorOverride(Origin + new Vector2(-10f, 0f));
            yield return Frames(2);
            Assert.AreEqual(1f, Origin.x - player.Position.x, 0.02f);
            Assert.AreEqual(1f / MaxDrag, player.Power, 0.01f);
        }

        [UnityTest]
        public IEnumerator SlowWall_EndsPlayerFlight()
        {
            CreateWall(SlowWallPath, new Vector2(0.525f, 0f), new Vector2(0.05f, 10f));
            BodySlingPlayer player = SpawnPlayer();
            yield return null;
            player.Press();
            player.SetCursorOverride(Origin + new Vector2(-MaxDrag, 0f));
            yield return Frames(2);
            player.Release();
            Assert.IsTrue(player.IsInFlight);

            int frames = 0;
            while (player.IsInFlight && frames < 100)
            {
                player.SetCursorOverride(player.Position); // no walking after the landing
                yield return null;
                frames++;
            }
            Assert.Less(frames * FrameTime, 0.2f + FrameTime, "the wall did not end the flight");
            Assert.AreEqual(0f, player.Position.x - Origin.x, 0.02f);
        }
    }
}
