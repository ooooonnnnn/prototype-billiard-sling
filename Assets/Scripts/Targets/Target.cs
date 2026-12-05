using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Root of a target (Target.prefab). Its hittable colliders (<see cref="HittableCollider"/>) score
    /// through it; colliders without a HittableCollider are non-hittable (they only bounce).
    /// </summary>
    public class Target : MonoBehaviour
    {
        /// <summary>The group this target belongs to (nearest <see cref="TargetGroup"/> above it), or null.</summary>
        public TargetGroup Group => transform.parent != null ? transform.parent.GetComponentInParent<TargetGroup>() : null;

        /// <summary>Score for a hit worth <paramref name="baseScore"/>: plus the group's bonus if this is its final target.</summary>
        public int ScoreFor(int baseScore)
        {
            TargetGroup group = Group;
            return group != null ? baseScore + group.BonusFor(this) : baseScore;
        }
    }
}
