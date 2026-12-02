using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BilliardSling.Tests
{
    /// <summary>
    /// A body held by the tether is not deflected by other rigidbodies (they still get pushed, and
    /// SlingDamage still fires), still bounces off static colliders, and collides normally again after
    /// release. Objects are built far from the origin.
    /// </summary>
    public class TetheredCollisionImmunityTests
    {
        private static readonly Vector2 Origin = new Vector2(1000f, 1000f);
        private const float VelocityTolerance = 0.05f;

        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in created)
                if (o != null)
                    Object.Destroy(o);
            created.Clear();
        }

        // ---------- helpers ----------

        private T Track<T>(T o) where T : Object
        {
            created.Add(o);
            return o;
        }

        private PhysicsMaterial2D Material(float bounciness) =>
            Track(new PhysicsMaterial2D("TestMaterial") { friction = 0.4f, bounciness = bounciness });

        private Tether CreatePlayer()
        {
            var player = Track(new GameObject("TestPlayer"));
            player.transform.position = Origin;
            var body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            player.AddComponent<CircleCollider2D>().radius = 0.5f;
            return player.AddComponent<Tether>();
        }

        private Rigidbody2D CreateBall(string name, Vector2 position, float mass = 1f, float bounciness = 0f)
        {
            var go = Track(new GameObject(name));
            go.transform.position = Origin + position;
            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.mass = mass;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var collider = go.AddComponent<CircleCollider2D>();
            collider.radius = 0.5f;
            collider.sharedMaterial = Material(bounciness);
            return body;
        }

        private TestGrabbable CreateGrabbable(Vector2 position, float bounciness = 0f) =>
            CreateBall("TestGrabbable", position, 1f, bounciness).gameObject.AddComponent<TestGrabbable>();

        private void CreateWall(Vector2 center, Vector2 size)
        {
            var go = Track(new GameObject("TestWall"));
            go.transform.position = Origin + center;
            go.AddComponent<BoxCollider2D>().size = size;
        }

        /// <summary>Grabs <paramref name="target"/> (slack rope: it is closer than ropeLength).</summary>
        private static void Grab(Tether tether, TestGrabbable target)
        {
            Assert.Less((target.Body.position - Origin).magnitude + 3f, tether.RopeLength, "test premise: rope stays slack");
            tether.Press(target.Body.position, target);
            Assert.AreEqual(Tether.TetherState.Attached, tether.State, "test premise: grabbed");
        }

        // ---------- tests ----------

        [UnityTest]
        public IEnumerator TetheredBodyKeepsVelocityThroughDynamicBody()
        {
            Tether tether = CreatePlayer();
            TestGrabbable held = CreateGrabbable(new Vector2(1.5f, -1f));
            Rigidbody2D other = CreateBall("Other", new Vector2(1.9f, 0.5f)); // off-centre: oblique hit
            yield return new WaitForFixedUpdate();

            Grab(tether, held);
            Vector2 velocity = new Vector2(0f, 4f);
            held.Body.linearVelocity = velocity;

            bool touched = false;
            for (int i = 0; i < 40; i++)
            {
                yield return new WaitForFixedUpdate();
                touched |= held.Body.IsTouching(other.GetComponent<Collider2D>()) || other.linearVelocity.sqrMagnitude > 0.01f;
                Assert.AreEqual(0f, (held.Body.linearVelocity - velocity).magnitude, VelocityTolerance,
                    $"tethered body deflected at step {i}: {held.Body.linearVelocity}");
            }

            Assert.IsTrue(touched, "test premise: the bodies collided");
            Assert.Greater(other.linearVelocity.magnitude, 0.5f, "the other body was not pushed");
            Assert.Greater(other.position.y - Origin.y, 0.6f, "the other body was not pushed along");
            tether.Release();
        }

        [UnityTest]
        public IEnumerator SwingingBodyOnTautRopeIsNotKickedByRigidbody()
        {
            Tether tether = CreatePlayer();
            tether.GetComponent<Rigidbody2D>().mass = 1000f; // keep the pivot still
            float rope = tether.RopeLength;
            TestGrabbable held = CreateGrabbable(new Vector2(rope, 0f));
            // A body flying outward hits the swinging body from the player's side (pushes it against the rope).
            float hitAngle = 25f * Mathf.Deg2Rad;
            Vector2 radial = new Vector2(Mathf.Cos(hitAngle), Mathf.Sin(hitAngle));
            Rigidbody2D other = CreateBall("Other", radial * (rope - 2.5f));
            yield return new WaitForFixedUpdate();

            tether.Press(held.Body.position, held);
            Assert.AreEqual(Tether.TetherState.Attached, tether.State, "test premise: grabbed");
            float speed = 6f;
            held.Body.linearVelocity = new Vector2(0f, speed);
            other.linearVelocity = radial * 6f;

            bool touched = false;
            for (int i = 0; i < 25; i++)
            {
                yield return new WaitForFixedUpdate();
                touched |= other.linearVelocity.magnitude < 5.9f;
                Vector2 offset = held.Body.position - Origin;
                Assert.AreEqual(rope, offset.magnitude, 0.05f, $"left the rope circle at step {i}");
                Assert.AreEqual(speed, held.Body.linearVelocity.magnitude, 0.1f, $"speed changed at step {i}");
                Assert.AreEqual(0f, Vector2.Dot(held.Body.linearVelocity, offset.normalized), 0.3f, $"radial kick at step {i}");
            }

            Assert.IsTrue(touched, "test premise: the bodies collided");
            tether.Release();
        }

        [UnityTest]
        public IEnumerator TetheredBodyStillBouncesOffStaticCollider()
        {
            Tether tether = CreatePlayer();
            TestGrabbable held = CreateGrabbable(new Vector2(1.5f, 0f), bounciness: 0.8f);
            CreateWall(new Vector2(1.5f, 1.6f), new Vector2(3f, 0.2f)); // no Rigidbody2D
            yield return new WaitForFixedUpdate();

            Grab(tether, held);
            held.Body.linearVelocity = new Vector2(0f, 4f);

            for (int i = 0; i < 30 && held.Body.linearVelocity.y > 0f; i++)
                yield return new WaitForFixedUpdate();

            Assert.Less(held.Body.linearVelocity.y, -2f, "tethered body did not bounce off the wall");
            Assert.Less(held.Body.position.y - Origin.y, 1.5f - 0.5f + 0.05f, "tethered body went into the wall");
            tether.Release();
        }

        [UnityTest]
        public IEnumerator AfterReleaseRigidbodyCollisionsAffectBodyAgain()
        {
            Tether tether = CreatePlayer();
            TestGrabbable thrown = CreateGrabbable(new Vector2(1.5f, -1f));
            Rigidbody2D other = CreateBall("Other", new Vector2(1.5f, 0.5f)); // head-on, equal mass
            yield return new WaitForFixedUpdate();

            Grab(tether, thrown);
            tether.Release();
            Assert.AreEqual(Tether.TetherState.Idle, tether.State);
            Assert.IsFalse(thrown.GetComponent<TetheredCollisionImmunity>().enabled, "immunity still on after release");

            thrown.Body.linearVelocity = new Vector2(0f, 4f);
            for (int i = 0; i < 30 && other.linearVelocity.sqrMagnitude < 0.01f; i++)
                yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            Assert.Greater(other.linearVelocity.y, 1f, "test premise: the bodies collided");
            Assert.Less(thrown.Body.linearVelocity.y, 3f, "released body not slowed by the collision");
        }

        [UnityTest]
        public IEnumerator SlingDamageStillHitsRigidbodyWhileTethered()
        {
            Tether tether = CreatePlayer();
            TestGrabbable held = CreateGrabbable(new Vector2(1.5f, -1f));
            Rigidbody2D other = CreateBall("OtherDamageable", new Vector2(1.5f, 0.5f));
            TestDamageable target = other.gameObject.AddComponent<TestDamageable>();
            yield return new WaitForFixedUpdate();

            Grab(tether, held);
            float speed = 6f;
            Assert.Greater(speed, tether.FastSpeedThreshold * 1.5f, "test premise: clearly fast");
            Vector2 velocity = new Vector2(0f, speed);
            held.Body.linearVelocity = velocity;

            for (int i = 0; i < 30 && target.HitCount == 0; i++)
                yield return new WaitForFixedUpdate();

            Assert.AreEqual(1, target.HitCount, "no damage on contact with the rigidbody");
            float expected = held.Body.mass * speed * tether.DamageFactor * held.GetComponent<SlingDamage>().DamageMultiplier;
            Assert.AreEqual(expected, target.Hits[0], 0.05f * expected, "wrong damage");
            Assert.AreEqual(0f, (held.Body.linearVelocity - velocity).magnitude, VelocityTolerance, "tethered body deflected");
            tether.Release();
        }
    }
}
