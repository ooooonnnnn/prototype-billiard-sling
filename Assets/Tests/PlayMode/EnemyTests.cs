using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BilliardSling.Tests
{
    public class EnemyTests
    {
        private readonly List<GameObject> created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in created)
                if (go != null)
                    Object.Destroy(go);
            created.Clear();
        }

        private static int Layer(string name)
        {
            int layer = LayerMask.NameToLayer(name);
            Assert.GreaterOrEqual(layer, 0, $"Physics layer \"{name}\" is missing (Project Settings > Tags and Layers).");
            return layer;
        }

        private GameObject Track(GameObject go)
        {
            created.Add(go);
            return go;
        }

        private Enemy CreateEnemy(Vector2 position)
        {
            GameObject go = Track(new GameObject("TestEnemy"));
            go.layer = Layer(EnemyLayers.Enemy);
            go.transform.position = position;
            go.AddComponent<SpriteRenderer>().color = Color.red;
            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.linearDamping = 2f;
            go.AddComponent<CircleCollider2D>().radius = 0.5f;

            var bar = new GameObject("HealthBar");
            bar.transform.SetParent(go.transform, false);
            bar.transform.localPosition = new Vector3(0f, 0.8f, 0f);
            var fill = new GameObject("Fill");
            fill.transform.SetParent(bar.transform, false);
            fill.transform.localScale = new Vector3(1f, 0.15f, 1f);

            go.AddComponent<Health>();
            go.AddComponent<KnockOut>();
            go.AddComponent<EnemyMovement>();
            Enemy enemy = go.AddComponent<Enemy>();
            bar.AddComponent<HealthBar>();
            return enemy;
        }

        private GameObject CreatePlayer(Vector2 position)
        {
            GameObject player = Track(new GameObject("TestPlayer"));
            player.tag = "Player";
            player.transform.position = position;
            return player;
        }

        private GameObject CreateObstacle(Vector2 position, Vector2 size)
        {
            GameObject obstacle = Track(new GameObject("TestObstacle"));
            obstacle.layer = Layer(EnemyLayers.Obstacle);
            obstacle.transform.position = position;
            obstacle.AddComponent<BoxCollider2D>().size = size;
            return obstacle;
        }

        [UnityTest]
        public IEnumerator DamageReducesHealthAndBarFraction()
        {
            Enemy enemy = CreateEnemy(Vector2.zero);
            HealthBar bar = enemy.GetComponentInChildren<HealthBar>();
            yield return null;
            Assert.AreEqual(1f, bar.Fraction, 1e-4f);

            float amount = enemy.KnockOut.KnockOutThreshold * 0.5f;
            enemy.Health.TakeDamage(amount);

            float expected = (enemy.Health.MaxHealth - amount) / enemy.Health.MaxHealth;
            Assert.AreEqual(enemy.Health.MaxHealth - amount, enemy.Health.CurrentHealth, 1e-4f);
            Assert.AreEqual(expected, enemy.Health.Fraction, 1e-4f);
            Assert.AreEqual(expected, bar.Fraction, 1e-4f);
        }

        [UnityTest]
        public IEnumerator BigHitDoesNotStunOrTint()
        {
            Enemy enemy = CreateEnemy(new Vector2(1000f, -1000f));
            var sprite = enemy.GetComponent<SpriteRenderer>();
            Color original = sprite.color;
            yield return null;

            float big = Mathf.Min(enemy.KnockOut.KnockOutThreshold * 2f, enemy.Health.MaxHealth * 0.9f);
            enemy.Health.TakeDamage(big);
            Assert.IsFalse(enemy.Health.IsDead, "test hit should not be lethal");
            Assert.IsFalse(enemy.KnockOut.IsKnockedOut, "big hit stunned");
            Assert.AreEqual(original, sprite.color, "big hit tinted");
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(enemy.Movement.enabled, "AI stopped after a big hit");
        }

        [UnityTest]
        public IEnumerator ConsciousEnemyIsGrabbable()
        {
            Enemy enemy = CreateEnemy(Vector2.zero);
            yield return null;

            Assert.IsFalse(enemy.KnockOut.IsKnockedOut);
            Assert.IsTrue(enemy.CanBeGrabbed, "conscious enemy not grabbable");
            enemy.Health.TakeDamage(enemy.Health.MaxHealth * 0.5f);
            Assert.IsTrue(enemy.CanBeGrabbed, "damaged enemy not grabbable");
        }

        [UnityTest]
        public IEnumerator AiPausedWhileFasterThanWalkSpeedAndResumesAfterSlowing()
        {
            GameObject player = CreatePlayer(new Vector2(1000f, 1000f));
            Enemy enemy = CreateEnemy(new Vector2(1000f, 1010f));
            enemy.Movement.Target = player.transform;
            Rigidbody2D body = enemy.Body;
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(enemy.Movement.enabled, "AI off before the launch");

            body.linearVelocity = new Vector2(10f, 0f); // flung sideways, away from the chase direction
            float walk = enemy.Movement.MaxSpeed + Enemy.FastSpeedTolerance;
            bool resumed = false;
            for (int i = 0; i < 500; i++)
            {
                yield return new WaitForFixedUpdate();
                float speed = body.linearVelocity.magnitude;
                if (enemy.Movement.enabled)
                {
                    resumed = true;
                    Assert.LessOrEqual(speed, walk + 0.5f, "AI resumed while still fast");
                    break;
                }
                Assert.IsTrue(enemy.IsMovingFast, $"AI off at {speed:F2} u/s without being fast");
                // Only linear damping slows it: no steering brake toward the player.
                Assert.Less(Mathf.Abs(body.linearVelocity.y), 1e-3f, "AI steered while fast");
            }
            Assert.IsTrue(resumed, "AI never resumed after slowing");
            Assert.IsFalse(enemy.IsMovingFast);
        }

        [UnityTest]
        public IEnumerator AiOffWhileGrabbed()
        {
            Enemy enemy = CreateEnemy(new Vector2(1000f, -1000f));
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(enemy.Movement.enabled);

            enemy.OnGrabbed();
            Assert.IsTrue(enemy.IsGrabbed);
            Assert.IsFalse(enemy.Movement.enabled, "AI driving while grabbed");
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(enemy.Movement.enabled, "AI driving while grabbed");

            enemy.OnReleased();
            enemy.Body.linearVelocity = Vector2.zero;
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(enemy.Movement.enabled, "AI did not resume after release");
        }

        [UnityTest]
        public IEnumerator DeathKnocksOutPermanentlyAndDespawns()
        {
            Enemy enemy = CreateEnemy(Vector2.zero);
            yield return null;

            bool died = false;
            enemy.Health.Died += () => died = true;
            enemy.Health.TakeDamage(enemy.Health.MaxHealth);

            Assert.IsTrue(died);
            Assert.IsTrue(enemy.Health.IsDead);
            Assert.IsTrue(enemy.KnockOut.IsKnockedOut);
            Assert.IsTrue(enemy.KnockOut.IsPermanent);
            Assert.IsTrue(enemy.CanBeGrabbed);
            Assert.IsFalse(enemy.Movement.enabled, "dead enemy's AI still on");
            Assert.AreEqual(enemy.KnockOut.KnockedOutColor, enemy.GetComponent<SpriteRenderer>().color, "dead enemy not tinted");

            enemy.Health.TakeDamage(10f);
            Assert.AreEqual(0f, enemy.Health.CurrentHealth);

            float despawn = enemy.DespawnDelay;
            float waitBeforeCheck = Mathf.Min(enemy.KnockOut.KnockOutDuration + 0.2f, despawn - 0.2f);
            if (waitBeforeCheck > 0f)
            {
                yield return new WaitForSeconds(waitBeforeCheck);
                Assert.IsTrue(enemy != null, "despawned too early");
                Assert.IsTrue(enemy.KnockOut.IsKnockedOut, "dead enemy recovered");
                Assert.IsFalse(enemy.Movement.enabled, "dead enemy's AI resumed");
            }

            yield return new WaitForSeconds(despawn - Mathf.Max(0f, waitBeforeCheck) + 0.3f);
            Assert.IsTrue(enemy == null, "dead enemy was not despawned");
        }

        [UnityTest]
        public IEnumerator MovesToPlayerAroundObstacle()
        {
            GameObject player = CreatePlayer(new Vector2(5f, 0f));
            CreateObstacle(Vector2.zero, new Vector2(1f, 3f));
            Enemy enemy = CreateEnemy(new Vector2(-5f, 0f));
            enemy.Movement.Target = player.transform;
            Rigidbody2D body = enemy.Body;

            float startDistance = Vector2.Distance(body.position, player.transform.position);
            float minDistance = startDistance;
            float maxAbsY = 0f;
            float peakSpeed = 0f;
            for (int i = 0; i < 500 && minDistance > 0.3f; i++)
            {
                yield return new WaitForFixedUpdate();
                minDistance = Mathf.Min(minDistance, Vector2.Distance(body.position, player.transform.position));
                maxAbsY = Mathf.Max(maxAbsY, Mathf.Abs(body.position.y));
                peakSpeed = Mathf.Max(peakSpeed, body.linearVelocity.magnitude);
            }

            Assert.Less(minDistance, 0.3f, $"did not reach the player (closest {minDistance:F2})");
            Assert.Greater(maxAbsY, 1.5f, "did not go around the obstacle");
            Assert.LessOrEqual(peakSpeed, enemy.Movement.MaxSpeed + 1e-2f, "exceeded max speed");
        }

        [UnityTest]
        public IEnumerator SpawnerPlacesEnemiesClearOfObstaclesAndPlayer()
        {
            GameObject player = CreatePlayer(Vector2.zero);
            int obstacleLayer = Layer(EnemyLayers.Obstacle);
            CreateObstacle(new Vector2(-4f, 2f), new Vector2(1.5f, 1.5f));
            CreateObstacle(new Vector2(4f, -2f), new Vector2(1.5f, 1.5f));
            CreateObstacle(new Vector2(4f, 2.5f), new Vector2(3f, 1f));

            GameObject template = Track(new GameObject("EnemyTemplate"));
            template.layer = Layer(EnemyLayers.Enemy);
            template.transform.position = new Vector2(100f, 100f);
            template.AddComponent<CircleCollider2D>().radius = 0.5f;

            GameObject spawnerObject = Track(new GameObject("Spawner"));
            spawnerObject.SetActive(false);
            var spawner = spawnerObject.AddComponent<EnemySpawner>();
            const int count = 6;
            var areaSize = new Vector2(14f, 8f);
            spawner.Configure(template, count, Vector2.zero, areaSize);
            spawnerObject.SetActive(true);
            yield return null;

            foreach (GameObject spawned in spawner.Spawned)
                Track(spawned);

            Assert.AreEqual(count, spawner.Spawned.Count);
            for (int i = 0; i < spawner.Spawned.Count; i++)
            {
                Vector2 p = spawner.Spawned[i].transform.position;
                Assert.LessOrEqual(Mathf.Abs(p.x), areaSize.x * 0.5f, "outside area");
                Assert.LessOrEqual(Mathf.Abs(p.y), areaSize.y * 0.5f, "outside area");
                Assert.IsNull(Physics2D.OverlapCircle(p, 0.5f, 1 << obstacleLayer), $"enemy {i} overlaps an obstacle at {p}");
                Assert.GreaterOrEqual(Vector2.Distance(p, player.transform.position), spawner.MinPlayerDistance, "too close to player");
                for (int j = 0; j < i; j++)
                {
                    Vector2 q = spawner.Spawned[j].transform.position;
                    Assert.GreaterOrEqual(Vector2.Distance(p, q), 1f, $"enemies {i} and {j} overlap");
                }
            }
        }
    }
}
