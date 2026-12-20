using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace BilliardSling.Tests
{
    /// <summary>BodySlingEnemySpawner refill and ComboCounter.prefab (objects built far from the origin).</summary>
    public class BodySlingSpawnerAndComboTests
    {
        private static readonly Vector2 Origin = new Vector2(1000f, 1000f);
        private readonly List<GameObject> created = new List<GameObject>();

        [SetUp]
        public void SetUp() => Time.captureDeltaTime = 0.02f; // every frame advances the game by exactly this

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            foreach (GameObject go in created)
                if (go != null)
                    Object.DestroyImmediate(go);
            created.Clear();
            foreach (BodySlingEnemy enemy in BodySlingEnemy.Active.ToArray())
                Object.DestroyImmediate(enemy.gameObject);
        }

        // ---------- helpers ----------

        private static T LoadPrefab<T>(string name) where T : Object
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<T>($"Assets/Prefabs/BodySling/{name}.prefab");
#else
            Assert.Ignore("Needs the Editor to load prefabs.");
            return null;
#endif
        }

        private static void SetField(object target, string name, object value) =>
            target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

        private BodySlingEnemySpawner CreateSpawner()
        {
            var go = new GameObject("TestSpawner");
            created.Add(go);
            go.SetActive(false);
            var spawner = go.AddComponent<BodySlingEnemySpawner>();
            SetField(spawner, "enemyPrefab", LoadPrefab<BodySlingEnemy>("BodySlingEnemy"));
            SetField(spawner, "arenaCenter", Origin);
            go.SetActive(true);
            return spawner;
        }

        private ComboCounter CreateCounter()
        {
            ComboCounter counter = Object.Instantiate(LoadPrefab<ComboCounter>("ComboCounter"), Origin, Quaternion.identity);
            created.Add(counter.gameObject);
            return counter;
        }

        private static float ShownAlpha(ComboCounter counter) => Mathf.Pow(FillOf(counter).color.a, 1f / 1.8f);

        private static Text FillOf(ComboCounter counter) =>
            counter.transform.Find("Canvas/Number/Fill").GetComponent<Text>();

        // ---------- spawner ----------

        [UnityTest]
        public IEnumerator Spawner_FillsTo20ClearOfEverything_AndRefillsInBatches()
        {
            var player = new GameObject("TestPlayer") { tag = "Player" };
            created.Add(player);
            player.transform.position = Origin;
            var wall = new GameObject("TestWall") { layer = LayerMask.NameToLayer("Obstacle") };
            created.Add(wall);
            wall.transform.position = Origin + new Vector2(8f, 0f);
            Collider2D wallCollider = wall.AddComponent<BoxCollider2D>();
            ((BoxCollider2D)wallCollider).size = new Vector2(4f, 4f);
            Physics2D.SyncTransforms();

            BodySlingEnemySpawner spawner = CreateSpawner();
            yield return null;
            Assert.AreEqual(20, spawner.AliveCount);
            BodySlingEnemy[] enemies = BodySlingEnemy.Active.ToArray();
            foreach (BodySlingEnemy enemy in enemies)
            {
                Vector2 spawnPoint = enemy.Position;
                Assert.IsTrue(spawner.Arena.Contains(spawnPoint));
                Assert.Greater(Vector2.Distance(spawnPoint, Origin), 3.4f, "away from the player");
                Assert.Greater(Vector2.Distance(spawnPoint, wallCollider.ClosestPoint(spawnPoint)), 0.9f, "clear of walls");
                foreach (BodySlingEnemy other in enemies)
                    if (other != enemy)
                        Assert.Greater(Vector2.Distance(spawnPoint, other.Position), 1f, "no overlap");
            }

            // Launched too slowly to fly: they stop and disappear in the next step.
            foreach (BodySlingEnemy enemy in enemies)
                enemy.HitByBody(Vector2.right, 0.1f, 240f);
            yield return null;
            Assert.AreEqual(0, spawner.AliveCount);

            var counts = new List<int> { 0 };
            for (int i = 0; i < 75; i++)
            {
                yield return null;
                if (spawner.AliveCount != counts[counts.Count - 1])
                    counts.Add(spawner.AliveCount);
            }
            CollectionAssert.AreEqual(new[] { 0, 9, 18, 20 }, counts);
        }

        // ---------- combo counter ----------

        [UnityTest]
        public IEnumerator Combo_CountsDuringChain_ThenHoldsAndFades()
        {
            ComboCounter counter = CreateCounter();
            BodySlingEvents.RaiseBounced();
            Assert.IsFalse(counter.IsVisible, "no chain yet");

            BodySlingEvents.RaiseFlightStarted();
            Assert.IsFalse(counter.IsVisible, "nothing shown before the first bounce");
            BodySlingEvents.RaiseBounced();
            BodySlingEvents.RaiseBounced();
            yield return null;
            Assert.IsTrue(counter.IsVisible);
            Assert.AreEqual("2", FillOf(counter).text);

            yield return new WaitForSeconds(0.35f);
            Assert.IsTrue(counter.IsChainActive, "the player may still be flying");
            Assert.AreEqual(0.18f, ShownAlpha(counter), 0.005f, "base alpha once the pulse is over");
            yield return new WaitForSeconds(0.2f);
            Assert.IsFalse(counter.IsChainActive);
            BodySlingEvents.RaiseBounced();
            Assert.AreEqual(2, counter.Count, "a bounce after the end doesn't count");

            yield return new WaitForSeconds(0.7f);
            Assert.AreEqual(0.18f, ShownAlpha(counter), 0.005f, "stays for a second");
            yield return new WaitForSeconds(0.6f);
            Assert.IsTrue(counter.IsVisible);
            Assert.Less(ShownAlpha(counter), 0.17f, "fading");
            yield return new WaitForSeconds(0.5f);
            Assert.IsFalse(counter.IsVisible);
        }

        [UnityTest]
        public IEnumerator Combo_LastsWhileAnEnemyIsLaunched_AndANewFlightRestartsIt()
        {
            ComboCounter counter = CreateCounter();
            BodySlingEnemy enemy = Object.Instantiate(LoadPrefab<BodySlingEnemy>("BodySlingEnemy"), Origin, Quaternion.identity);
            created.Add(enemy.gameObject);

            BodySlingEvents.RaiseFlightStarted();
            enemy.HitByBody(Vector2.right, 15f, 0f); // flies 3.58 s (damped from 11.25 to the stop speed 1.875)
            BodySlingEvents.RaiseBounced();
            yield return new WaitForSeconds(3.3f);
            Assert.IsTrue(counter.IsChainActive);
            yield return new WaitForSeconds(0.6f);
            Assert.IsFalse(counter.IsChainActive);
            Assert.IsTrue(counter.IsVisible);

            BodySlingEvents.RaiseFlightStarted();
            Assert.IsFalse(counter.IsVisible);
            BodySlingEvents.RaiseBounced();
            Assert.AreEqual(1, counter.Count);
        }
    }
}
