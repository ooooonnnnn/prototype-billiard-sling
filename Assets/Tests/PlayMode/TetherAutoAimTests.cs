using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BilliardSling.Tests
{
    /// <summary>
    /// TetherAutoAim target selection. Objects are built far from the origin; any enemy or grabbable
    /// left in the scene by other tests (e.g. Level01's spawned enemies) is deactivated for the test
    /// and reactivated afterwards, so only the test's own objects are candidates.
    /// "Projectiles" here are test-only TestGrabbables (any non-Enemy IGrabbable counts).
    /// </summary>
    public class TetherAutoAimTests
    {
        private const float Tolerance = 1e-3f;
        private static readonly Vector2 Origin = new Vector2(1000f, 1000f);

        private readonly List<GameObject> created = new List<GameObject>();
        private readonly List<GameObject> hidden = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            foreach (MonoBehaviour behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude))
            {
                if ((behaviour is Enemy || behaviour is IGrabbable) && behaviour.gameObject.activeSelf)
                {
                    behaviour.gameObject.SetActive(false);
                    hidden.Add(behaviour.gameObject);
                }
            }
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in created)
                if (go != null)
                    Object.Destroy(go);
            created.Clear();
            foreach (GameObject go in hidden)
                if (go != null)
                    go.SetActive(true);
            hidden.Clear();
        }

        // ---------- helpers ----------

        private GameObject Track(GameObject go)
        {
            created.Add(go);
            return go;
        }

        private TetherAutoAim CreatePlayer()
        {
            var player = Track(new GameObject("TestPlayer"));
            player.transform.position = Origin;
            var body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            player.AddComponent<CircleCollider2D>().radius = 0.5f;
            player.AddComponent<Tether>();
            return player.AddComponent<TetherAutoAim>();
        }

        private static Tether TetherOf(TetherAutoAim aim) => aim.GetComponent<Tether>();

        /// <summary>A real Enemy (with its required components), AI off, kinematic so it stays put.</summary>
        private Enemy CreateEnemy(Vector2 position)
        {
            var go = Track(new GameObject("TestEnemy"));
            go.transform.position = Origin + position;
            go.AddComponent<SpriteRenderer>();
            var body = go.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            go.AddComponent<CircleCollider2D>().radius = 0.5f;
            go.AddComponent<Health>();
            go.AddComponent<KnockOut>();
            go.AddComponent<EnemyMovement>();
            Enemy enemy = go.AddComponent<Enemy>();
            enemy.Movement.enabled = false; // Enemy.Awake turns the AI on
            return enemy;
        }

        private TestGrabbable CreateGrabbable(Vector2 position)
        {
            var go = Track(new GameObject("TestGrabbable"));
            go.transform.position = Origin + position;
            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            go.AddComponent<CircleCollider2D>().radius = 0.5f;
            return go.AddComponent<TestGrabbable>();
        }

        private static void KnockOut(Enemy enemy)
        {
            enemy.Health.TakeDamage(enemy.KnockOut.KnockOutThreshold);
            Assert.IsTrue(enemy.CanBeGrabbed, "test premise: knocked-out enemy is grabbable");
        }

        private static void AssertAimsAt(TetherAutoAim aim, Vector2 expectedRelative)
        {
            Assert.IsTrue(aim.TryGetAimPoint(out Vector2 point), "no target chosen");
            Assert.AreEqual(0f, (point - (Origin + expectedRelative)).magnitude, Tolerance,
                $"aimed at {point - Origin}, expected {expectedRelative}");
        }

        // ---------- flowchart branches (component, scene objects) ----------

        [UnityTest]
        public IEnumerator Rule1_GrabbableEnemyInRangeBeatsCloserProjectileAndConsciousEnemy()
        {
            TetherAutoAim aim = CreatePlayer();
            Assert.AreEqual(5f, TetherOf(aim).MaxDistance, Tolerance, "test premise: reach 5");
            Enemy knocked = CreateEnemy(new Vector2(4f, 0f));
            CreateEnemy(new Vector2(-1f, 0f));        // conscious, closer
            CreateGrabbable(new Vector2(0f, 2f));     // projectile, closer
            yield return new WaitForFixedUpdate();
            KnockOut(knocked);

            AssertAimsAt(aim, new Vector2(4f, 0f));
        }

        [UnityTest]
        public IEnumerator Rule1_ClosestOfSeveralGrabbableEnemiesInRange()
        {
            TetherAutoAim aim = CreatePlayer();
            Enemy a = CreateEnemy(new Vector2(3f, 0f));
            Enemy b = CreateEnemy(new Vector2(0f, -2f));
            Enemy c = CreateEnemy(new Vector2(1.5f, 1.5f)); // 2.12 away: not the closest
            CreateEnemy(new Vector2(1f, 0f));                 // conscious: ignored by rule 1
            yield return new WaitForFixedUpdate();
            KnockOut(a);
            KnockOut(b);
            KnockOut(c);

            AssertAimsAt(aim, new Vector2(0f, -2f));
        }

        [UnityTest]
        public IEnumerator Rule2_ProjectileInRangeBeatsConsciousEnemyInRange()
        {
            TetherAutoAim aim = CreatePlayer();
            CreateEnemy(new Vector2(1f, 0f));         // conscious, closer, in range
            Enemy far = CreateEnemy(new Vector2(20f, 0f));
            CreateGrabbable(new Vector2(4f, 0f));
            CreateGrabbable(new Vector2(0f, 3f));
            CreateGrabbable(new Vector2(-4.5f, 0f));
            yield return new WaitForFixedUpdate();
            KnockOut(far);                            // grabbable enemy, but out of range

            AssertAimsAt(aim, new Vector2(0f, 3f));
        }

        [UnityTest]
        public IEnumerator Rule3_ClosestGrabbableAnyDistance_Projectile()
        {
            TetherAutoAim aim = CreatePlayer();
            CreateEnemy(new Vector2(2f, 0f));         // conscious, in range
            Enemy knocked = CreateEnemy(new Vector2(0f, 12f));
            CreateGrabbable(new Vector2(-8f, 0f));
            CreateGrabbable(new Vector2(10f, 0f));
            yield return new WaitForFixedUpdate();
            KnockOut(knocked);

            AssertAimsAt(aim, new Vector2(-8f, 0f));
        }

        [UnityTest]
        public IEnumerator Rule3_ClosestGrabbableAnyDistance_GrabbableEnemy()
        {
            TetherAutoAim aim = CreatePlayer();
            CreateEnemy(new Vector2(2f, 0f));         // conscious, in range
            Enemy knocked = CreateEnemy(new Vector2(0f, -7f));
            CreateGrabbable(new Vector2(9f, 0f));
            yield return new WaitForFixedUpdate();
            KnockOut(knocked);

            AssertAimsAt(aim, new Vector2(0f, -7f));
        }

        [UnityTest]
        public IEnumerator Rule4_NothingGrabbableAimsAtClosestEnemy()
        {
            TetherAutoAim aim = CreatePlayer();
            CreateEnemy(new Vector2(20f, 0f));
            CreateEnemy(new Vector2(0f, -12f));
            CreateEnemy(new Vector2(3f, 3f));
            TestGrabbable locked = CreateGrabbable(new Vector2(1f, 0f));
            locked.canBeGrabbed = false;              // not grabbable right now: not a candidate
            yield return new WaitForFixedUpdate();

            AssertAimsAt(aim, new Vector2(3f, 3f));
        }

        [UnityTest]
        public IEnumerator Rule5_NothingAtAllAimsAtCursorAndFires()
        {
            TetherAutoAim aim = CreatePlayer();
            Tether tether = TetherOf(aim);
            Vector2 cursor = Origin + new Vector2(-3f, 2f);
            aim.SetCursorOverride(cursor);
            yield return new WaitForFixedUpdate();

            Assert.IsTrue(aim.TryGetAimPoint(out Vector2 point), "no aim point with nothing in the scene");
            Assert.AreEqual(0f, (point - cursor).magnitude, Tolerance, "did not aim at the cursor");

            tether.Press(point);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(Tether.TetherState.Extending, tether.State, "tether did not fire");
            Vector2 tipDirection = (tether.TipPosition - Origin).normalized;
            Assert.Greater(Vector2.Dot(tipDirection, (cursor - Origin).normalized), 0.999f, "tip not heading to the cursor");
            tether.Release();
        }

        [UnityTest]
        public IEnumerator FiringAtChosenTargetGrabsIt()
        {
            TetherAutoAim aim = CreatePlayer();
            Tether tether = TetherOf(aim);
            TestGrabbable near = CreateGrabbable(new Vector2(2f, 3f));
            CreateGrabbable(new Vector2(-4f, 0f));
            yield return new WaitForFixedUpdate();

            Assert.IsTrue(aim.TryGetAimPoint(out Vector2 point));
            tether.Press(point);
            for (int i = 0; i < 50 && tether.State != Tether.TetherState.Attached; i++)
                yield return new WaitForFixedUpdate();

            Assert.AreEqual(Tether.TetherState.Attached, tether.State, "did not attach");
            Assert.AreSame(near, tether.Grabbed, "grabbed the wrong target");
            tether.Release();
        }

        // ---------- the selection rules on plain lists ----------

        private static List<Vector2> L(params Vector2[] points) => new List<Vector2>(points);

        [Test]
        public void TryChooseRules()
        {
            Vector2 from = Vector2.zero;
            var none = new List<Vector2>();

            Assert.IsFalse(TetherAutoAim.TryChoose(from, 5f, none, none, none, out _), "nothing -> false (cursor)");

            Assert.IsTrue(TetherAutoAim.TryChoose(from, 5f,
                L(new Vector2(5f, 0f), new Vector2(9f, 0f)), L(new Vector2(1f, 0f)), L(new Vector2(0.5f, 0f)), out Vector2 p));
            Assert.AreEqual(new Vector2(5f, 0f), p, "1: grabbable enemy exactly at range counts as in range");

            Assert.IsTrue(TetherAutoAim.TryChoose(from, 5f,
                L(new Vector2(6f, 0f)), L(new Vector2(5.5f, 0f), new Vector2(0f, 4f), new Vector2(3f, 0f)),
                L(new Vector2(1f, 0f)), out p));
            Assert.AreEqual(new Vector2(3f, 0f), p, "2: closest projectile in range, over a closer conscious enemy");

            Assert.IsTrue(TetherAutoAim.TryChoose(from, 5f,
                L(new Vector2(30f, 0f), new Vector2(0f, 9f)), L(new Vector2(10f, 0f)), L(new Vector2(1f, 0f)), out p));
            Assert.AreEqual(new Vector2(0f, 9f), p, "3: closest grabbable (enemy) at any distance");

            Assert.IsTrue(TetherAutoAim.TryChoose(from, 5f,
                L(new Vector2(30f, 0f)), L(new Vector2(20f, 0f), new Vector2(0f, -8f)), L(new Vector2(1f, 0f)), out p));
            Assert.AreEqual(new Vector2(0f, -8f), p, "3: closest grabbable (projectile) at any distance");

            Assert.IsTrue(TetherAutoAim.TryChoose(from, 5f, none, none,
                L(new Vector2(20f, 0f), new Vector2(0f, -8f)), out p));
            Assert.AreEqual(new Vector2(0f, -8f), p, "4: nothing grabbable -> closest enemy");
        }
    }
}
