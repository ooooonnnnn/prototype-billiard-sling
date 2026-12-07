using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BilliardSling.Tests
{
    /// <summary>
    /// Grab kick: when the tether attaches to an enemy, the enemy gets an impulse along the rope tangent
    /// closest to the player's velocity. Objects are built far from the origin; the player's velocity is
    /// set directly (no PlayerMovement), bodies have no gravity or damping, and the rope (5) is slack
    /// at the 2-unit grab distance, so the enemy's velocity after one step is exactly the kick.
    /// </summary>
    public class GrabKickTests
    {
        private const float Tolerance = 1e-3f;
        private const float Impulse = 0.3f;
        private const float MinSpeed = 0.1f;
        private const float EnemyMass = 0.2f;
        private static readonly Vector2 Origin = new Vector2(1000f, 1000f);
        private static readonly Vector2 EnemyOffset = new Vector2(2f, 0f);

        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in created)
                if (o != null)
                    Object.Destroy(o);
            created.Clear();
        }

        private T Track<T>(T o) where T : Object
        {
            created.Add(o);
            return o;
        }

        private Tether CreatePlayer(Vector2 velocity)
        {
            var player = Track(new GameObject("TestPlayer"));
            player.transform.position = Origin;
            var body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.linearDamping = 0f;
            body.freezeRotation = true;
            body.linearVelocity = velocity;
            player.AddComponent<CircleCollider2D>().radius = 0.5f;
            var tether = player.AddComponent<Tether>();
            var settings = Track(ScriptableObject.CreateInstance<GrabKickSettings>());
            settings.kickImpulse = Impulse;
            settings.minPlayerSpeed = MinSpeed;
            tether.GrabKickSettings = settings;
            return tether;
        }

        private Rigidbody2D CreateBody(string name, Vector2 offset)
        {
            var go = Track(new GameObject(name));
            go.transform.position = Origin + offset;
            go.AddComponent<SpriteRenderer>();
            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.linearDamping = 0f;
            body.freezeRotation = true;
            body.mass = EnemyMass;
            go.AddComponent<CircleCollider2D>().radius = 0.5f;
            return body;
        }

        /// <summary>A real Enemy (with its required components), AI off.</summary>
        private Enemy CreateEnemy(Vector2 offset)
        {
            GameObject go = CreateBody("TestEnemy", offset).gameObject;
            go.AddComponent<Health>();
            go.AddComponent<KnockOut>();
            go.AddComponent<EnemyMovement>();
            Enemy enemy = go.AddComponent<Enemy>();
            enemy.Movement.enabled = false;
            return enemy;
        }

        private static float KickSpeed => Impulse / EnemyMass; // 1.5 u/s

        /// <summary>Rope direction (player -> body centre, normalized) at the moment of the last grab.</summary>
        private Vector2 ropeAtGrab;

        /// <summary>Tangent of <paramref name="rope"/> on the side of <paramref name="playerVelocity"/>.</summary>
        private static Vector2 ExpectedTangent(Vector2 rope, Vector2 playerVelocity)
        {
            Vector2 t = new Vector2(-rope.y, rope.x).normalized;
            return Vector2.Dot(t, playerVelocity) >= 0f ? t : -t;
        }

        private IEnumerator InstantGrab(Tether tether, IGrabbable target)
        {
            yield return new WaitForFixedUpdate();
            ropeAtGrab = (target.Body.position - tether.GetComponent<Rigidbody2D>().position).normalized;
            tether.Press(target.Body.position, target);
            Assert.AreEqual(Tether.TetherState.Attached, tether.State, "test premise: instant grab");
            yield return new WaitForFixedUpdate();
        }

        [UnityTest]
        public IEnumerator Kick_IsTheTangentClosestToPlayerVelocity_PositiveSide()
        {
            Tether tether = CreatePlayer(new Vector2(1f, 2f));  // rope ~ along +x: tangents ~ +-y, +y is closer
            Enemy enemy = CreateEnemy(EnemyOffset);
            yield return InstantGrab(tether, enemy);

            Vector2 v = enemy.Body.linearVelocity;
            Assert.AreEqual(0f, Vector2.Dot(v, ropeAtGrab), Tolerance, $"kick must be tangential, got {v}");
            Assert.AreEqual(KickSpeed, v.magnitude, Tolerance, $"velocity change = impulse / mass, got {v}");
            Assert.Greater(v.y, 1.4f, $"the tangent on the +y side, got {v}");
        }

        [UnityTest]
        public IEnumerator Kick_IsTheTangentClosestToPlayerVelocity_NegativeSide()
        {
            Tether tether = CreatePlayer(new Vector2(-1f, -2f));
            Enemy enemy = CreateEnemy(EnemyOffset);
            yield return InstantGrab(tether, enemy);

            Vector2 v = enemy.Body.linearVelocity;
            Assert.AreEqual(0f, Vector2.Dot(v, ropeAtGrab), Tolerance, $"kick must be tangential, got {v}");
            Assert.AreEqual(KickSpeed, v.magnitude, Tolerance, $"velocity change = impulse / mass, got {v}");
            Assert.Less(v.y, -1.4f, $"the tangent on the -y side, got {v}");
        }

        [UnityTest]
        public IEnumerator Kick_DiagonalRope_PerpendicularToRope()
        {
            Tether tether = CreatePlayer(new Vector2(3f, 0f));
            Enemy enemy = CreateEnemy(new Vector2(1.5f, 1.5f)); // rope along (1,1): tangents (-1,1)/(1,-1); (1,-1) is closer to +x
            yield return InstantGrab(tether, enemy);

            Vector2 expected = ExpectedTangent(ropeAtGrab, new Vector2(3f, 0f)) * KickSpeed; // ~ (1,-1) direction
            Assert.Greater(Vector2.Dot(expected.normalized, new Vector2(1f, -1f).normalized), 0.99f, "test premise");
            Assert.AreEqual(0f, (enemy.Body.linearVelocity - expected).magnitude, Tolerance,
                $"got {enemy.Body.linearVelocity}, expected {expected}");
        }

        [UnityTest]
        public IEnumerator Kick_AlsoOnTipGrab()
        {
            Tether tether = CreatePlayer(new Vector2(0f, -1f));
            Enemy enemy = CreateEnemy(EnemyOffset);
            yield return new WaitForFixedUpdate();
            tether.Press(enemy.Body.position);               // no target: the tip flies and hits it
            for (int i = 0; i < 20 && tether.State != Tether.TetherState.Attached; i++)
                yield return new WaitForFixedUpdate();
            Assert.AreEqual(Tether.TetherState.Attached, tether.State, "test premise: tip grabbed the enemy");
            Vector2 rope = enemy.Body.position - (Vector2)tether.transform.position;
            yield return new WaitForFixedUpdate();

            Vector2 v = enemy.Body.linearVelocity;
            Assert.AreEqual(KickSpeed, v.magnitude, Tolerance, $"kick speed, got {v}");
            Assert.AreEqual(0f, Vector2.Dot(v, rope.normalized), 0.05f, "kick perpendicular to the rope");
            Assert.Less(v.y, 0f, "kick on the side of the player's velocity (-y)");
        }

        [UnityTest]
        public IEnumerator NoKick_WhenPlayerIsNearlyStill()
        {
            foreach (Vector2 playerVelocity in new[] { Vector2.zero, new Vector2(0f, MinSpeed * 0.5f) })
            {
                Tether tether = CreatePlayer(playerVelocity);
                Enemy enemy = CreateEnemy(EnemyOffset);
                yield return InstantGrab(tether, enemy);

                Assert.AreEqual(0f, enemy.Body.linearVelocity.magnitude, Tolerance,
                    $"player velocity {playerVelocity}: no kick expected");
                TearDown();
            }
        }

        [UnityTest]
        public IEnumerator NoKick_ForNonEnemyGrabbable()
        {
            Tether tether = CreatePlayer(new Vector2(1f, 2f));
            TestGrabbable grabbable = CreateBody("TestGrabbable", EnemyOffset).gameObject.AddComponent<TestGrabbable>();
            yield return InstantGrab(tether, grabbable);

            Assert.AreEqual(1, grabbable.GrabbedCount, "test premise: grabbed");
            Assert.AreEqual(0f, grabbable.Body.linearVelocity.magnitude, Tolerance, "no kick on a non-enemy");
        }

        [UnityTest]
        public IEnumerator Kick_OncePerGrab()
        {
            Tether tether = CreatePlayer(new Vector2(0f, 2f));
            Enemy enemy = CreateEnemy(EnemyOffset);
            yield return InstantGrab(tether, enemy);
            Assert.AreEqual(KickSpeed, enemy.Body.linearVelocity.magnitude, Tolerance, "first kick");

            for (int i = 0; i < 10; i++)
            {
                yield return new WaitForFixedUpdate();
                Assert.AreEqual(KickSpeed, enemy.Body.linearVelocity.magnitude, Tolerance,
                    $"step {i}: no further kick while held");
            }

            Vector2 before = enemy.Body.linearVelocity;
            tether.Release();                                   // a new grab kicks again
            tether.Press(enemy.Body.position, enemy);
            Assert.AreEqual(Tether.TetherState.Attached, tether.State, "test premise: regrabbed");
            Vector2 rope = (enemy.Body.position - (Vector2)tether.transform.position).normalized;
            yield return new WaitForFixedUpdate();
            Vector2 change = enemy.Body.linearVelocity - before;
            Assert.AreEqual(KickSpeed, change.magnitude, 0.01f, $"second grab: one kick, change {change}");
            Assert.AreEqual(0f, Vector2.Dot(change.normalized, rope), 0.01f, "second kick tangential");
        }
    }
}
