using UnityEngine;

namespace BilliardSling
{
    /// <summary>Physics layer names used by enemies, and the fallback for unset layer masks.</summary>
    public static class EnemyLayers
    {
        public const string Obstacle = "Obstacle";
        public const string Enemy = "Enemy";

        /// <summary>Body sling walls that block the player and walking enemies only.</summary>
        public const string SlowWall = "SlowWall";

        /// <summary>Returns <paramref name="mask"/>, or the named layers if the mask is Nothing.</summary>
        public static LayerMask OrDefault(LayerMask mask, params string[] layerNames) =>
            mask.value != 0 ? mask : (LayerMask)LayerMask.GetMask(layerNames);

        public static ContactFilter2D Filter(LayerMask mask)
        {
            var filter = new ContactFilter2D();
            filter.SetLayerMask(mask);
            filter.useTriggers = false;
            return filter;
        }
    }
}
