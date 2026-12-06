using System;
using System.Collections.Generic;
using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Root of a target (Target.prefab), on a static Rigidbody2D so the collision callbacks of all its
    /// child colliders arrive here. Holds the hittable zones and their scores (<see cref="HittableZones"/>,
    /// built into a runtime dictionary). When a projectile (a body with <see cref="SlingDamage"/>) hits a
    /// zone while damaging (armed and impact speed at or above its threshold), raises
    /// <see cref="ScoreEvents.Gain"/> once per contact with the zone's score (+ the group's final-target
    /// bonus) at the contact point. A collider of the target that is not in the dictionary is
    /// non-hittable (it only bounces).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class Target : MonoBehaviour
    {
        /// <summary>One hittable zone: a collider of this target and the score for a damaging hit on it.</summary>
        [Serializable]
        public struct ZoneScore
        {
            public Collider2D zone;
            [Min(0)] public int score;

            public ZoneScore(Collider2D zone, int score)
            {
                this.zone = zone;
                this.score = Mathf.Max(0, score);
            }
        }

        [Tooltip("The hittable zones (colliders of this target) and the score for a damaging hit on each. " +
                 "Colliders not listed are non-hittable.")]
        [SerializeField] private List<ZoneScore> hittableZones = new List<ZoneScore>();

        private Dictionary<Collider2D, int> zoneScores;

        public IReadOnlyList<ZoneScore> HittableZones => hittableZones;

        /// <summary>Zone collider -> score, built from <see cref="HittableZones"/>.</summary>
        public IReadOnlyDictionary<Collider2D, int> ZoneScores => Scores;

        private Dictionary<Collider2D, int> Scores
        {
            get
            {
                if (zoneScores == null)
                    RebuildScores();
                return zoneScores;
            }
        }

        /// <summary>The group this target belongs to (nearest <see cref="TargetGroup"/> above it), or null.</summary>
        public TargetGroup Group => transform.parent != null ? transform.parent.GetComponentInParent<TargetGroup>() : null;

        private void Awake() => RebuildScores();

        private void OnValidate() => zoneScores = null;

        private void RebuildScores()
        {
            zoneScores = new Dictionary<Collider2D, int>();
            foreach (ZoneScore entry in hittableZones)
                if (entry.zone != null)
                    zoneScores[entry.zone] = Mathf.Max(0, entry.score);
        }

        /// <summary>Sets (or adds) the score of a hittable zone (used when building a target in code).</summary>
        public void SetZoneScore(Collider2D zone, int score)
        {
            if (zone == null)
                return;
            int index = hittableZones.FindIndex(e => e.zone == zone);
            if (index >= 0)
                hittableZones[index] = new ZoneScore(zone, score);
            else
                hittableZones.Add(new ZoneScore(zone, score));
            RebuildScores();
        }

        /// <summary>The zone's own score, if <paramref name="zone"/> is a hittable zone of this target.</summary>
        public bool TryGetZoneScore(Collider2D zone, out int score)
        {
            score = 0;
            return zone != null && Scores.TryGetValue(zone, out score);
        }

        /// <summary>Score for a hit worth <paramref name="baseScore"/>: plus the group's bonus if this is its final target.</summary>
        public int ScoreFor(int baseScore)
        {
            TargetGroup group = Group;
            return group != null ? baseScore + group.BonusFor(this) : baseScore;
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            // otherCollider = this target's collider that was hit.
            if (!TryGetZoneScore(collision.otherCollider, out int zoneScore))
                return;

            Rigidbody2D body = collision.rigidbody;
            if (body == null)
                return;

            var projectile = body.GetComponent<SlingDamage>();
            // Same damaging condition as SlingDamage: armed, and impact speed at or above the threshold.
            if (projectile == null || !projectile.IsArmed || !projectile.IsFast(collision.relativeVelocity.magnitude))
                return;

            Vector2 point = collision.contactCount > 0
                ? collision.GetContact(0).point
                : (Vector2)collision.otherCollider.bounds.center;
            ScoreEvents.Gain(ScoreFor(zoneScore), point);
        }
    }

#if UNITY_EDITOR
    /// <summary>Draws a <see cref="Target.ZoneScore"/> entry on one line: zone collider | score.</summary>
    [UnityEditor.CustomPropertyDrawer(typeof(Target.ZoneScore))]
    internal class ZoneScoreDrawer : UnityEditor.PropertyDrawer
    {
        public override void OnGUI(Rect position, UnityEditor.SerializedProperty property, GUIContent label)
        {
            const float scoreWidth = 70f;
            const float gap = 4f;
            UnityEditor.EditorGUI.BeginProperty(position, label, property);
            float height = UnityEditor.EditorGUIUtility.singleLineHeight;
            var zoneRect = new Rect(position.x, position.y, position.width - scoreWidth - gap, height);
            var scoreRect = new Rect(zoneRect.xMax + gap, position.y, scoreWidth, height);
            UnityEditor.EditorGUI.PropertyField(zoneRect, property.FindPropertyRelative("zone"), GUIContent.none);
            UnityEditor.EditorGUI.PropertyField(scoreRect, property.FindPropertyRelative("score"), GUIContent.none);
            UnityEditor.EditorGUI.EndProperty();
        }

        public override float GetPropertyHeight(UnityEditor.SerializedProperty property, GUIContent label) =>
            UnityEditor.EditorGUIUtility.singleLineHeight;
    }
#endif
}
