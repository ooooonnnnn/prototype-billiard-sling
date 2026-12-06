using System.Collections.Generic;
using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Root of a target group (TargetGroup.prefab): references its targets (child Target instances)
    /// and the final target. A hit on a hittable zone of the final target scores the zone's score plus
    /// <see cref="FinalTargetBonus"/>. The number of targets is not enforced.
    /// </summary>
    public class TargetGroup : MonoBehaviour
    {
        [Tooltip("The targets in this group.")]
        [SerializeField] private List<Target> targets = new List<Target>();

        [Tooltip("The final target: hitting it gives the bonus on top of its score.")]
        [SerializeField] private Target finalTarget;

        [Tooltip("Extra points added to the score of a hit on the final target's hittable zones.")]
        [SerializeField, Min(0)] private int finalTargetBonus = 200;

        public IReadOnlyList<Target> Targets => targets;

        public Target FinalTarget
        {
            get => finalTarget;
            set => finalTarget = value;
        }

        public int FinalTargetBonus
        {
            get => finalTargetBonus;
            set => finalTargetBonus = Mathf.Max(0, value);
        }

        /// <summary>The bonus a hit on <paramref name="target"/> adds: the final-target bonus for the final target, else 0.</summary>
        public int BonusFor(Target target) =>
            target != null && target == finalTarget ? finalTargetBonus : 0;

        /// <summary>Sets the targets (used when building a group in code).</summary>
        public void SetTargets(IEnumerable<Target> newTargets)
        {
            targets.Clear();
            targets.AddRange(newTargets);
        }
    }
}
