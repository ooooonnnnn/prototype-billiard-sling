using System;
using UnityEngine;

namespace BilliardSling
{
    /// <summary>How hard an impact is. Below the bump speed there is no impact at all (no damage, no bounce counted).</summary>
    public enum ImpactTier { None, Bump, Hit, Crash }

    /// <summary>One value per impact tier.</summary>
    [Serializable]
    public struct TierValues
    {
        public float bump;
        public float hit;
        public float crash;

        public TierValues(float bump, float hit, float crash)
        {
            this.bump = bump;
            this.hit = hit;
            this.crash = crash;
        }

        public float For(ImpactTier tier) =>
            tier == ImpactTier.Crash ? crash : tier == ImpactTier.Hit ? hit : tier == ImpactTier.Bump ? bump : 0f;
    }

    /// <summary>
    /// Tunables shared by all <see cref="BodySlingEnemy"/>s. Launch speeds are "internal" speeds: a
    /// launched enemy visibly moves at <see cref="visibleSpeedFactor"/> times its internal speed.
    /// </summary>
    [CreateAssetMenu(fileName = "BodySlingEnemySettings", menuName = "Billiard Sling/Body Sling Enemy Settings")]
    public class BodySlingEnemySettings : ScriptableObject
    {
        [Header("Wander")]
        [Tooltip("Walking speed, units/s.")]
        [Min(0f)] public float wanderSpeed = 1.571f;
        [Tooltip("Min / max distance of a new wander point, units.")]
        public Vector2 wanderDistance = new Vector2(2.07f, 5.54f);
        [Tooltip("Min / max seconds before a new wander point is picked even if the current one wasn't reached.")]
        public Vector2 wanderInterval = new Vector2(1.9f, 3.4f);
        [Tooltip("A wander point closer than this counts as reached, units.")]
        [Min(0f)] public float wanderReachedDistance = 0.393f;
        [Tooltip("Wander points keep this gap between the enemy's edge and the arena's edge, units.")]
        [Min(0f)] public float arenaMargin = 0.25f;
        [Tooltip("Player distance band in which the enemy sidesteps: x = nearest, y = farthest (strongest at x, zero at y).")]
        public Vector2 sidestepRange = new Vector2(1.893f, 3.929f);
        [Tooltip("Sidestep speed at the near end of the band, units/s.")]
        [Min(0f)] public float sidestepSpeed = 0.607f;
        [Tooltip("Closer to the player than this the enemy backs off, units.")]
        [Min(0f)] public float retreatDistance = 1.714f;
        [Tooltip("Back-off speed, units/s.")]
        [Min(0f)] public float retreatSpeed = 0.679f;
        [Tooltip("Share of an overlap by which each of two walking enemies is pushed out, per simulation step.")]
        [Range(0f, 1f)] public float separation = 0.65f;

        [Header("Launch")]
        [Tooltip("Visible speed = internal speed x this.")]
        [Min(0f)] public float visibleSpeedFactor = 0.75f;
        [Tooltip("Internal speed lost per second, units/s².")]
        [Min(0f)] public float deceleration = 10.902f;
        [Tooltip("The launch ends below this internal speed, units/s.")]
        [Min(0f)] public float stopSpeed = 2.5f;
        [Tooltip("The launch ends after this many seconds at the latest.")]
        [Min(0f)] public float maxLaunchDuration = 3.8f;
        [Tooltip("Seconds standing still after a launch.")]
        [Min(0f)] public float postLaunchStagger = 0.45f;

        [Header("Impact tiers (internal speed into the surface)")]
        [Tooltip("Slower than this: no impact.")]
        [Min(0f)] public float minImpactSpeed = 2.143f;
        [Tooltip("Slower than this: bump.")]
        [Min(0f)] public float bumpMaxSpeed = 7.857f;
        [Tooltip("Slower than this: hit, otherwise crash.")]
        [Min(0f)] public float hitMaxSpeed = 17.143f;

        [Header("Walls")]
        [Tooltip("Share of the speed into the wall that is returned (0 = slides along it, 1 = full bounce).")]
        [Min(0f)] public float wallBounce = 0.65f;
        [Tooltip("Damage the launched enemy takes from a wall, by tier.")]
        public TierValues wallDamage = new TierValues(1f, 4f, 10f);
        [Tooltip("Seconds between two wall damages.")]
        [Min(0f)] public float wallDamageCooldown = 0.06f;

        [Header("Enemy to enemy")]
        [Tooltip("Share of the impact speed passed to the struck enemy, by tier (before the boost).")]
        public TierValues transfer = new TierValues(0.40f, 0.75f, 0.93f);
        [Tooltip("Multiplies the transfer.")]
        [Min(0f)] public float transferBoost = 1.15f;
        [Tooltip("Upper limit of transfer x boost.")]
        [Min(0f)] public float maxTransfer = 1.05f;
        [Tooltip("Upper limit of any speed given by an enemy impact, units/s.")]
        [Min(0f)] public float maxChainSpeed = 38.571f;
        [Tooltip("The struck enemy is only launched if it would get at least this internal speed, units/s.")]
        [Min(0f)] public float minChainSpeed = 6.4286f;
        [Tooltip("How many launches in a row an impact can pass on; the last one still damages but launches nobody.")]
        [Min(0)] public int maxChainDepth = 3;
        [Tooltip("Damage to the struck enemy, by tier.")]
        public TierValues impactDamage = new TierValues(5f, 17f, 34f);
        [Tooltip("Extra damage per enemy already hit during the same launch (0.15 = +15%).")]
        [Min(0f)] public float multiHitBonus = 0.15f;
        [Tooltip("Upper limit of the multi-hit bonus.")]
        [Min(0f)] public float maxMultiHitBonus = 0.45f;
        [Tooltip("The launched enemy takes this share of the impact damage itself.")]
        [Min(0f)] public float selfDamageRatio = 0.22f;
        [Tooltip("Seconds a struck enemy that isn't launched stands still, by tier.")]
        public TierValues impactStagger = new TierValues(0.25f, 0.5f, 0.8f);
        [Tooltip("Share of the impact speed with which the launched enemy bounces back off the struck one.")]
        [Min(0f)] public float rebound = 0.4225f;
        [Tooltip("Lowest bounce-back speed, units/s.")]
        [Min(0f)] public float minReboundSpeed = 1.786f;
        [Tooltip("Share of the sideways speed the launched enemy keeps, by tier.")]
        public TierValues sidewaysKeep = new TierValues(0.59f, 0.59f, 0.69f);
        [Tooltip("Seconds before the same two enemies can hit each other again.")]
        [Min(0f)] public float pairCooldown = 0.16f;

        [Header("Score")]
        [Tooltip("Score for damaging a live enemy with the player's body or a launched enemy.")]
        [Min(0)] public int hitScore = 5;
        [Tooltip("Score for such a hit when it kills (instead of hitScore).")]
        [Min(0)] public int killScore = 15;

        public ImpactTier TierOf(float speed)
        {
            if (speed < minImpactSpeed) return ImpactTier.None;
            if (speed < bumpMaxSpeed) return ImpactTier.Bump;
            return speed < hitMaxSpeed ? ImpactTier.Hit : ImpactTier.Crash;
        }
    }
}
