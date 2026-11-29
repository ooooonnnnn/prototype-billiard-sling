using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BilliardSling.Tests
{
    /// <summary>Level01 walls and obstacles: layout and blocking the player.</summary>
    public class LevelBoundsTests
    {
        private const float Tolerance = 0.02f;
        private const float DesignAspect = 16f / 9f;
        private const float PlayerRadius = 0.5f;
        // Physics steps to drive from the spawn into a wall: the farthest wall is ~26 units away at 6 u/s (~4.4 s).
        private const int WallSteps = 400;

        private PlayerMovement movement;
        private Rigidbody2D body;

        [UnitySetUp]
        public IEnumerator LoadLevel()
        {
            yield return SceneManager.LoadSceneAsync("Level01", LoadSceneMode.Single);
            // These tests are about level geometry only: keep enemies out so they can't push the player.
            var spawner = Object.FindAnyObjectByType<EnemySpawner>();
            if (spawner != null)
                spawner.gameObject.SetActive(false);
            foreach (var enemy in Object.FindObjectsByType<Enemy>())
                Object.Destroy(enemy.gameObject);
            movement = GameObject.FindWithTag("Player").GetComponent<PlayerMovement>();
            body = movement.GetComponent<Rigidbody2D>();
            movement.SetTargetOverride(body.position);
        }

        private static Bounds WallBounds(string name)
        {
            var wall = GameObject.Find("Level/" + name);
            Assert.IsNotNull(wall, name + " missing");
            Assert.AreEqual(LayerMask.NameToLayer("Obstacle"), wall.layer, name + " not on Obstacle layer");
            return wall.GetComponent<Collider2D>().bounds;
        }

        [UnityTest]
        public IEnumerator WallsLineTheCameraViewAndEverythingIsInside()
        {
            yield return null;
            Camera cam = Camera.main;
            float halfH = cam.orthographicSize;
            float halfW = halfH * DesignAspect;
            Vector2 c = cam.transform.position;

            Assert.AreEqual(c.y + halfH, WallBounds("Wall_Top").max.y, Tolerance);
            Assert.AreEqual(c.y - halfH, WallBounds("Wall_Bottom").min.y, Tolerance);
            Assert.AreEqual(c.x - halfW, WallBounds("Wall_Left").min.x, Tolerance);
            Assert.AreEqual(c.x + halfW, WallBounds("Wall_Right").max.x, Tolerance);

            var level = GameObject.Find("Level");
            int obstacleLayer = LayerMask.NameToLayer("Obstacle");
            foreach (var col in level.GetComponentsInChildren<Collider2D>())
            {
                Assert.AreEqual(obstacleLayer, col.gameObject.layer, col.name + " not on Obstacle layer");
                Assert.IsNull(col.attachedRigidbody, col.name + " should be a static collider");
                Bounds b = col.bounds;
                Assert.GreaterOrEqual(b.min.x, c.x - halfW - Tolerance, col.name);
                Assert.LessOrEqual(b.max.x, c.x + halfW + Tolerance, col.name);
                Assert.GreaterOrEqual(b.min.y, c.y - halfH - Tolerance, col.name);
                Assert.LessOrEqual(b.max.y, c.y + halfH + Tolerance, col.name);
                // Player spawn area stays clear.
                Assert.Greater(Mathf.Sqrt(b.SqrDistance(Vector3.zero)), 2f, col.name + " too close to spawn");
            }
        }

        private IEnumerator DriveInto(Vector2 start, Vector2 target, int steps, System.Action<Vector2> eachStep)
        {
            body.position = start;
            body.linearVelocity = Vector2.zero;
            movement.transform.position = start;
            movement.SetTargetOverride(target);
            for (int i = 0; i < steps; i++)
            {
                yield return new WaitForFixedUpdate();
                eachStep(body.position);
            }
        }

        // After DriveInto: the player keeps pushing into the wall and must rest against it (no bounce jitter).
        private IEnumerator AssertRestsAt(Vector2 contact, string wall)
        {
            float maxDrift = 0f, maxSpeed = 0f;
            for (int i = 0; i < 50; i++)
            {
                yield return new WaitForFixedUpdate();
                maxDrift = Mathf.Max(maxDrift, Vector2.Distance(body.position, contact));
                maxSpeed = Mathf.Max(maxSpeed, body.linearVelocity.magnitude);
            }
            Assert.Less(maxDrift, 0.05f, "not resting against " + wall);
            Assert.Less(maxSpeed, 0.05f, "jittering against " + wall);
        }

        [UnityTest]
        public IEnumerator PlayerStopsAtEveryWall()
        {
            float inX = WallBounds("Wall_Right").min.x - PlayerRadius;
            float inXl = WallBounds("Wall_Left").max.x + PlayerRadius;
            float inY = WallBounds("Wall_Top").min.y - PlayerRadius;
            float inYb = WallBounds("Wall_Bottom").max.y + PlayerRadius;

            float maxX = float.MinValue;
            yield return DriveInto(Vector2.zero, new Vector2(100f, 0f), WallSteps, p => maxX = Mathf.Max(maxX, p.x));
            Assert.LessOrEqual(maxX, inX + Tolerance, "passed through right wall");
            Assert.AreEqual(inX, maxX, 0.05f, "did not reach right wall");
            yield return AssertRestsAt(new Vector2(inX, 0f), "right wall");

            float minX = float.MaxValue;
            yield return DriveInto(Vector2.zero, new Vector2(-100f, 0f), WallSteps, p => minX = Mathf.Min(minX, p.x));
            Assert.GreaterOrEqual(minX, inXl - Tolerance, "passed through left wall");
            Assert.AreEqual(inXl, minX, 0.05f, "did not reach left wall");
            yield return AssertRestsAt(new Vector2(inXl, 0f), "left wall");

            float maxY = float.MinValue;
            yield return DriveInto(Vector2.zero, new Vector2(0f, 100f), WallSteps, p => maxY = Mathf.Max(maxY, p.y));
            Assert.LessOrEqual(maxY, inY + Tolerance, "passed through top wall");
            Assert.AreEqual(inY, maxY, 0.05f, "did not reach top wall");
            yield return AssertRestsAt(new Vector2(0f, inY), "top wall");

            float minY = float.MaxValue;
            yield return DriveInto(Vector2.zero, new Vector2(0f, -100f), WallSteps, p => minY = Mathf.Min(minY, p.y));
            Assert.GreaterOrEqual(minY, inYb - Tolerance, "passed through bottom wall");
            Assert.AreEqual(inYb, minY, 0.05f, "did not reach bottom wall");
            yield return AssertRestsAt(new Vector2(0f, inYb), "bottom wall");
        }

        [UnityTest]
        public IEnumerator PlayerStopsAtBoxAndCircleObstacles()
        {
            // From below into the centre of box A.
            Bounds box = GameObject.Find("Level/Obstacle_Box_A").GetComponent<Collider2D>().bounds;
            float stopY = box.min.y - PlayerRadius;
            float maxY = float.MinValue;
            yield return DriveInto(new Vector2(box.center.x, stopY - 2f), box.center, 150, p => maxY = Mathf.Max(maxY, p.y));
            Assert.LessOrEqual(maxY, stopY + Tolerance, "passed into box");
            Assert.AreEqual(stopY, maxY, 0.05f, "did not reach box");

            // From above into the centre of circle A.
            var circle = GameObject.Find("Level/Obstacle_Circle_A").GetComponent<CircleCollider2D>();
            Vector2 centre = circle.bounds.center;
            float radius = circle.bounds.extents.x;
            float minDist = float.MaxValue;
            yield return DriveInto(centre + Vector2.up * (radius + PlayerRadius + 2f), centre, 150,
                p => minDist = Mathf.Min(minDist, Vector2.Distance(p, centre)));
            Assert.GreaterOrEqual(minDist, radius + PlayerRadius - Tolerance, "passed into circle");
            Assert.AreEqual(radius + PlayerRadius, minDist, 0.05f, "did not reach circle");
        }
    }
}
