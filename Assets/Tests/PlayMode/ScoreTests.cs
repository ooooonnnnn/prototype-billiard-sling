using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace BilliardSling.Tests
{
    /// <summary>Score total, popup colour / motion / fade, and sling-hit scoring on enemies.</summary>
    public class ScoreTests
    {
        private const float Threshold = 5f;

        // Built far away from any scene content other tests may leave loaded (Level01).
        private static readonly Vector2 Origin = new Vector2(1000f, 1000f);
        private readonly List<GameObject> created = new List<GameObject>();
        private readonly List<(int amount, Vector2 position)> events = new List<(int, Vector2)>();

        [SetUp]
        public void SetUp()
        {
            events.Clear();
            ScoreEvents.ScoreGained += Record;
        }

        [TearDown]
        public void TearDown()
        {
            ScoreEvents.ScoreGained -= Record;
            foreach (GameObject go in created)
                if (go != null)
                    Object.Destroy(go);
            created.Clear();
        }

        private void Record(int amount, Vector2 position) => events.Add((amount, position));

        private GameObject Track(GameObject go)
        {
            created.Add(go);
            return go;
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, name);
            field.SetValue(target, value);
        }

        private static IEnumerator Steps(int count)
        {
            for (int i = 0; i < count; i++)
                yield return new WaitForFixedUpdate();
        }

        private static Gradient BlackToWhite()
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.black, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }

        private ScorePopup CreatePopup(float rise, float unfaded, float fade)
        {
            var go = Track(new GameObject("TestPopup"));
            go.transform.position = Origin;
            go.SetActive(false);
            var popup = go.AddComponent<ScorePopup>();
            var textGo = new GameObject("Text");
            textGo.transform.SetParent(go.transform, false);
            SetField(popup, "text", textGo.AddComponent<Text>());
            SetField(popup, "colorByScore", BlackToWhite());
            SetField(popup, "bestScoreForColor", 10f);
            SetField(popup, "riseDistance", rise);
            SetField(popup, "unfadedDuration", unfaded);
            SetField(popup, "fadeTime", fade);
            go.SetActive(true);
            return popup;
        }

        // ---- score keeper ----

        [UnityTest]
        public IEnumerator KeeperStartsAtZeroAndAddsGains()
        {
            var go = Track(new GameObject("TestScoreKeeper"));
            go.SetActive(false);
            var keeper = go.AddComponent<ScoreKeeper>();
            var text = go.AddComponent<Text>();
            SetField(keeper, "scoreText", text);
            go.SetActive(true);
            yield return null;

            Assert.AreEqual(0, keeper.Score);
            Assert.AreEqual("0", text.text);

            ScoreEvents.Gain(5, Origin);
            ScoreEvents.Gain(15, Origin);
            ScoreEvents.Gain(0, Origin); // ignored
            Assert.AreEqual(20, keeper.Score);
            Assert.AreEqual("20", text.text);
            Assert.AreEqual(2, events.Count);
        }

        [UnityTest]
        public IEnumerator KeeperSpawnsPopupAtEventPosition()
        {
            ScorePopup prefab = CreatePopup(1f, 5f, 5f); // template
            var go = Track(new GameObject("TestScoreKeeper"));
            go.SetActive(false);
            var keeper = go.AddComponent<ScoreKeeper>();
            SetField(keeper, "popupPrefab", prefab);
            go.SetActive(true);
            yield return null;

            Vector2 at = Origin + new Vector2(3f, 4f);
            ScoreEvents.Gain(15, at);
            var popups = new List<ScorePopup>(Object.FindObjectsByType<ScorePopup>(FindObjectsInactive.Exclude));
            popups.Remove(prefab);
            Assert.AreEqual(1, popups.Count);
            Track(popups[0].gameObject);
            Assert.AreEqual(15, popups[0].Amount);
            Assert.AreEqual("15", popups[0].Text.text);
            Assert.Less(Vector2.Distance(at, popups[0].transform.position), 1e-3f);
        }

        // ---- popup ----

        [Test]
        public void PopupColourFollowsGradientAndClampsAtBest()
        {
            Gradient g = BlackToWhite();
            Assert.AreEqual(0.5f, ScorePopup.ColorFor(g, 5f, 10f).r, 0.02f);
            Assert.AreEqual(0.25f, ScorePopup.ColorFor(g, 2.5f, 10f).r, 0.02f);
            Assert.AreEqual(1f, ScorePopup.ColorFor(g, 10f, 10f).r, 0.02f);
            Assert.AreEqual(1f, ScorePopup.ColorFor(g, 40f, 10f).r, 0.02f, "not clamped at bestScoreForColor");
        }

        [UnityTest]
        public IEnumerator PopupShowsColouredAmount()
        {
            ScorePopup popup = CreatePopup(1f, 5f, 5f);
            popup.Show(5);
            Assert.AreEqual("5", popup.Text.text);
            Assert.AreEqual(0.5f, popup.Text.color.r, 0.02f);
            Assert.AreEqual(1f, popup.Text.color.a, 1e-4f);
            popup.Show(25);
            Assert.AreEqual(1f, popup.Text.color.r, 0.02f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PopupRisesThenFadesAndIsDestroyed()
        {
            const float rise = 2f, unfaded = 0.3f, fade = 0.3f;
            ScorePopup popup = CreatePopup(rise, unfaded, fade);
            popup.Show(10);
            Vector3 start = popup.transform.position;

            float risePrev = 0f;
            bool sawFading = false;
            while (popup != null)
            {
                float age = popup.Age;
                float alpha = popup.Text.color.a;
                float height = popup.transform.position.y - start.y;
                Assert.AreEqual(rise * Mathf.Clamp01(age / (unfaded + fade)), height, 1e-3f, "rise at age " + age);
                Assert.GreaterOrEqual(height, risePrev - 1e-4f, "popup moved down");
                risePrev = height;
                if (age < unfaded)
                    Assert.AreEqual(1f, alpha, 1e-4f, "faded before unfadedDuration");
                else
                {
                    Assert.AreEqual(1f - (age - unfaded) / fade, alpha, 1e-3f, "fade at age " + age);
                    if (alpha > 0.05f && alpha < 0.95f)
                        sawFading = true;
                }
                Assert.Less(age, unfaded + fade + 0.1f, "popup outlived its lifetime");
                yield return null;
            }

            Assert.IsTrue(sawFading, "never observed a partly faded frame");
            Assert.AreEqual(rise, risePrev, 0.15f, "did not rise by riseDistance");
            Assert.AreEqual(rise, CreatePopup(rise, unfaded, fade).RiseAt(unfaded + fade), 1e-5f);
        }

        // ---- enemy scoring through SlingDamage ----

        private Enemy CreateEnemy(Vector2 position, string name = "TestEnemy")
        {
            var go = Track(new GameObject(name));
            go.transform.position = position;
            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            go.AddComponent<CircleCollider2D>().radius = 0.5f;
            go.AddComponent<Health>(); // max health 100
            go.AddComponent<KnockOut>();
            go.AddComponent<EnemyMovement>().enabled = false;
            Enemy enemy = go.AddComponent<Enemy>();
            return enemy;
        }

        private static SlingDamage Sling(GameObject go, float mass, float speed)
        {
            var body = go.GetComponent<Rigidbody2D>();
            body.mass = mass;
            var sling = go.AddComponent<SlingDamage>();
            sling.Configure(Threshold, 1f);
            body.linearVelocity = new Vector2(speed, 0f);
            sling.BeginHold();
            return sling;
        }

        /// <summary>An inanimate slung body (no IDamageable) moving toward +x.</summary>
        private SlingDamage CreateSlungBody(float mass, float speed)
        {
            var go = Track(new GameObject("TestSlung"));
            go.transform.position = Origin;
            var body = go.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            go.AddComponent<BoxCollider2D>().size = Vector2.one;
            return Sling(go, mass, speed);
        }

        [UnityTest]
        public IEnumerator DamagingHitOnEnemyScoresHitScore()
        {
            CreateSlungBody(1f, 12f); // 12 damage, not lethal
            Enemy enemy = CreateEnemy(Origin + new Vector2(2f, 0f));
            yield return Steps(25);

            Assert.Less(enemy.Health.CurrentHealth, enemy.Health.MaxHealth);
            Assert.IsFalse(enemy.Health.IsDead);
            Assert.AreEqual(1, events.Count);
            Assert.AreEqual(5, events[0].amount);
        }

        [UnityTest]
        public IEnumerator KillingHitScoresHitPlusKillAsOneEvent()
        {
            CreateSlungBody(10f, 15f); // 150 damage > 100 health
            Enemy enemy = CreateEnemy(Origin + new Vector2(2f, 0f));
            yield return Steps(25);

            Assert.IsTrue(enemy.Health.IsDead);
            Assert.AreEqual(1, events.Count);
            Assert.AreEqual(15, events[0].amount);
        }

        [UnityTest]
        public IEnumerator HitBelowThresholdScoresNothing()
        {
            CreateSlungBody(10f, Threshold * 0.5f);
            Enemy enemy = CreateEnemy(Origin + new Vector2(2f, 0f));
            yield return Steps(60);

            Assert.AreEqual(enemy.Health.MaxHealth, enemy.Health.CurrentHealth);
            Assert.AreEqual(0, events.Count);
        }

        [UnityTest]
        public IEnumerator SlungEnemySelfDamageNeverScores()
        {
            // A slung enemy killing itself on a damageable wall: no score at all.
            Enemy slung = CreateEnemy(Origin, "TestSlungEnemy");
            Sling(slung.gameObject, 10f, 15f);
            var wall = Track(new GameObject("TestWall"));
            wall.transform.position = Origin + new Vector2(2f, 0f);
            wall.AddComponent<BoxCollider2D>().size = new Vector2(0.2f, 2f);
            var wallDamage = wall.AddComponent<TestDamageable>();
            yield return Steps(25);

            Assert.AreEqual(1, wallDamage.HitCount);
            Assert.IsTrue(slung.Health.IsDead, "slung enemy should have died from self-damage");
            Assert.AreEqual(0, events.Count);
        }

        [UnityTest]
        public IEnumerator SlungEnemyHittingEnemyScoresOnlyForTheStruckOne()
        {
            Enemy slung = CreateEnemy(Origin + new Vector2(0f, -50f), "TestSlungEnemy");
            Sling(slung.gameObject, 1f, 12f); // 12 damage each way, not lethal
            Enemy struck = CreateEnemy(Origin + new Vector2(2f, -50f));
            yield return Steps(25);

            Assert.Less(slung.Health.CurrentHealth, slung.Health.MaxHealth, "no self-damage happened");
            Assert.Less(struck.Health.CurrentHealth, struck.Health.MaxHealth);
            Assert.AreEqual(1, events.Count);
            Assert.AreEqual(5, events[0].amount);
            // At the struck enemy (still at rest where it was placed when hit), not at the slung one.
            Assert.Less(Vector2.Distance(events[0].position, Origin + new Vector2(2f, -50f)), 0.1f);
        }
    }
}
