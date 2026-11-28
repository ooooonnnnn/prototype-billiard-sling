using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BilliardSling.Tests
{
    public class PlayerQuickHitTests
    {
        private const float Tolerance = 1e-2f;

        // Far away from anything a previously loaded scene (Level01: player, walls, enemies) may contain.
        private static readonly Vector2 Origin = new Vector2(1000f, 1000f);
        private readonly List<Object> spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in spawned)
                if (o != null)
                    Object.Destroy(o);
            spawned.Clear();
        }

        private PlayerQuickHit CreatePlayer()
        {
            var player = new GameObject("TestPlayer");
            spawned.Add(player);
            player.transform.position = Origin;
            var body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.bodyType = RigidbodyType2D.Kinematic; // stays put; only the hit is under test
            var hit = player.AddComponent<PlayerQuickHit>();
            hit.HitMask = 1 << 0; // targets live on the Default layer in these tests
            return hit;
        }

        /// <param name="offset">Position relative to the test player.</param>
        private TestDamageable CreateTarget(Vector2 offset, bool kinematic = false)
        {
            var go = new GameObject("TestTarget");
            spawned.Add(go);
            go.transform.position = Origin + offset;
            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            if (kinematic)
                body.bodyType = RigidbodyType2D.Kinematic;
            go.AddComponent<CircleCollider2D>().radius = 0.5f;
            return go.AddComponent<TestDamageable>();
        }

        [UnityTest]
        public IEnumerator DamagesTargetsInsideRadiusOnlyAndOncePerTarget()
        {
            PlayerQuickHit hit = CreatePlayer();
            TestDamageable inside = CreateTarget(new Vector2(1f, 0f));
            TestDamageable outside = CreateTarget(new Vector2(hit.Radius + 1f, 0f)); // edge 0.5 beyond radius

            // A target made of two colliders must still be damaged only once.
            TestDamageable multi = CreateTarget(new Vector2(0f, -1f));
            var extra = new GameObject("ExtraCollider");
            extra.transform.SetParent(multi.transform, false);
            extra.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            extra.AddComponent<CircleCollider2D>().radius = 0.3f;

            yield return new WaitForFixedUpdate();
            Assert.IsTrue(hit.TryHit());

            Assert.AreEqual(1, inside.HitCount, "target inside radius not damaged once");
            Assert.AreEqual(hit.Damage, inside.TotalDamage, 1e-5f);
            Assert.AreEqual(0, outside.HitCount, "target outside radius was damaged");
            Assert.AreEqual(1, multi.HitCount, "multi-collider target damaged more than once");
        }

        [UnityTest]
        public IEnumerator KnockbackPushesTargetsAwayFromPlayer()
        {
            PlayerQuickHit hit = CreatePlayer();
            TestDamageable target = CreateTarget(new Vector2(0.8f, 0.6f));
            TestDamageable outside = CreateTarget(new Vector2(-(hit.Radius + 1f), 0f));
            var body = target.GetComponent<Rigidbody2D>();
            var outsideBody = outside.GetComponent<Rigidbody2D>();

            yield return new WaitForFixedUpdate();
            hit.TryHit();
            yield return new WaitForFixedUpdate();

            Vector2 v = body.linearVelocity;
            Vector2 expectedDir = new Vector2(0.8f, 0.6f).normalized;
            Assert.Greater(Vector2.Dot(v.normalized, expectedDir), 0.999f, "not pushed directly away from player");
            Assert.AreEqual(hit.KnockbackImpulse / body.mass, v.magnitude, Tolerance, "impulse magnitude");
            Assert.Less(outsideBody.linearVelocity.magnitude, 1e-4f, "target outside radius was pushed");
        }

        [UnityTest]
        public IEnumerator CooldownBlocksSecondHitUntilItElapses()
        {
            PlayerQuickHit hit = CreatePlayer();
            TestDamageable target = CreateTarget(new Vector2(1f, 0f), kinematic: true);

            yield return new WaitForFixedUpdate();
            Assert.IsTrue(hit.TryHit(), "first hit");
            Assert.IsFalse(hit.TryHit(), "second hit during cooldown should do nothing");
            Assert.AreEqual(1, target.HitCount);

            yield return new WaitForSeconds(hit.Cooldown * 0.5f);
            Assert.IsFalse(hit.TryHit(), "hit halfway through cooldown should do nothing");
            Assert.AreEqual(1, target.HitCount);

            yield return new WaitForSeconds(hit.Cooldown * 0.5f + 0.05f);
            Assert.IsTrue(hit.TryHit(), "hit after cooldown");
            Assert.AreEqual(2, target.HitCount);
        }

        [UnityTest]
        public IEnumerator FlashShowsOnHitSizedToRadiusThenHides()
        {
            PlayerQuickHit hit = CreatePlayer();

            var texture = new Texture2D(4, 4);
            spawned.Add(texture);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f); // 1 unit
            spawned.Add(sprite);
            var flashGo = new GameObject("Flash");
            flashGo.transform.SetParent(hit.transform, false);
            var flash = flashGo.AddComponent<SpriteRenderer>();
            flash.sprite = sprite;
            hit.Flash = flash;

            Assert.IsFalse(flash.enabled, "flash visible before hitting");

            yield return null;
            hit.TryHit();
            Assert.IsTrue(flash.enabled, "flash not shown on hit");
            Assert.AreEqual(1f, flash.color.a, 1e-5f);
            float diameter = sprite.bounds.size.x * flash.transform.lossyScale.x;
            Assert.AreEqual(2f * hit.Radius, diameter, 1e-4f, "flash not sized to the hit radius");

            yield return new WaitForSeconds(hit.FlashDuration + 0.1f);
            Assert.IsFalse(flash.enabled, "flash still visible after its duration");
        }
    }
}
