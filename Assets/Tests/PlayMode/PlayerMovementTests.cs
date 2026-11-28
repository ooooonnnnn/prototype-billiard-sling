using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BilliardSling.Tests
{
    public class PlayerMovementTests
    {
        private const float Tolerance = 1e-3f;
        private GameObject player;

        [TearDown]
        public void TearDown()
        {
            if (player != null)
                Object.Destroy(player);
        }

        private PlayerMovement CreatePlayer(Vector2 position)
        {
            player = new GameObject("TestPlayer");
            player.transform.position = position;
            var body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            player.AddComponent<CircleCollider2D>().radius = 0.5f;
            return player.AddComponent<PlayerMovement>();
        }

        [UnityTest]
        public IEnumerator AcceleratesToMaxSpeedWithoutExceedingIt()
        {
            PlayerMovement movement = CreatePlayer(new Vector2(-8f, 0f));
            var body = movement.GetComponent<Rigidbody2D>();
            movement.SetTargetOverride(new Vector2(8f, 0f));

            float peak = 0f;
            int stepsToMax = -1;
            for (int i = 0; i < 50; i++)
            {
                yield return new WaitForFixedUpdate();
                float speed = body.linearVelocity.magnitude;
                peak = Mathf.Max(peak, speed);
                if (stepsToMax < 0 && speed >= movement.MaxSpeed - Tolerance)
                    stepsToMax = i + 1;
            }

            Assert.LessOrEqual(peak, movement.MaxSpeed + Tolerance, "exceeded max speed");
            Assert.Greater(stepsToMax, 0, "never reached max speed");
            float expectedSteps = movement.MaxSpeed / (movement.Acceleration * Time.fixedDeltaTime);
            Assert.LessOrEqual(stepsToMax, Mathf.CeilToInt(expectedSteps) + 1, "acceleration slower than configured");
        }

        [UnityTest]
        public IEnumerator ReachesTargetAndSettlesWithoutJitter()
        {
            PlayerMovement movement = CreatePlayer(new Vector2(-6f, -3f));
            var body = movement.GetComponent<Rigidbody2D>();
            var target = new Vector2(4f, 2f);
            movement.SetTargetOverride(target);

            // ~11 units at 6 u/s plus arrival: well under 5 seconds.
            for (int i = 0; i < 250; i++)
                yield return new WaitForFixedUpdate();

            Assert.Less(Vector2.Distance(body.position, target), 0.05f, "did not reach target");

            // Settled: stays on target with ~zero velocity for another second.
            float maxDrift = 0f, maxSpeed = 0f;
            for (int i = 0; i < 50; i++)
            {
                yield return new WaitForFixedUpdate();
                maxDrift = Mathf.Max(maxDrift, Vector2.Distance(body.position, target));
                maxSpeed = Mathf.Max(maxSpeed, body.linearVelocity.magnitude);
            }
            Assert.Less(maxDrift, 0.05f, "drifted / orbited around target");
            Assert.Less(maxSpeed, 0.05f, "still moving / jittering on target");
        }

        [UnityTest]
        public IEnumerator FollowsMovingTargetWithoutOvershootingMaxSpeed()
        {
            PlayerMovement movement = CreatePlayer(Vector2.zero);
            var body = movement.GetComponent<Rigidbody2D>();

            float peak = 0f;
            for (int i = 0; i < 200; i++)
            {
                float t = i * Time.fixedDeltaTime;
                // Target circles faster than the player can follow.
                movement.SetTargetOverride(new Vector2(Mathf.Cos(t * 4f), Mathf.Sin(t * 4f)) * 4f);
                yield return new WaitForFixedUpdate();
                peak = Mathf.Max(peak, body.linearVelocity.magnitude);
            }
            Assert.LessOrEqual(peak, movement.MaxSpeed + Tolerance);

            // Stop the target and ensure the player settles on it.
            var final = new Vector2(1f, 1f);
            movement.SetTargetOverride(final);
            for (int i = 0; i < 200; i++)
                yield return new WaitForFixedUpdate();
            Assert.Less(Vector2.Distance(body.position, final), 0.05f);
            Assert.Less(body.linearVelocity.magnitude, 0.05f);
        }
    }
}
