using System.Collections.Generic;
using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Picks what the tether is fired at (the cursor is not used). At press time, from the player's
    /// position, with "in range" = target centre within the tether's <see cref="Tether.MaxDistance"/>:
    /// <list type="number">
    /// <item>an enemy in range -> the closest enemy;</item>
    /// <item>else a grabbable in range -> the closest grabbable;</item>
    /// <item>else -> the closest enemy (any distance);</item>
    /// <item>no enemies at all -> the closest grabbable (any distance);</item>
    /// <item>nothing at all -> no target (the tether does not fire).</item>
    /// </list>
    /// "Enemy" = any object with an <see cref="Enemy"/> component (conscious, knocked out or dead);
    /// "grabbable" = any other <see cref="IGrabbable"/>. Closest = smallest distance to the target
    /// centre (its Rigidbody2D position, else its transform). No line-of-sight check.
    /// </summary>
    [RequireComponent(typeof(Tether), typeof(Rigidbody2D))]
    public class TetherAutoAim : MonoBehaviour
    {
        private readonly List<Vector2> enemyCentres = new List<Vector2>();
        private readonly List<Vector2> grabbableCentres = new List<Vector2>();
        private Tether tether;
        private Rigidbody2D playerBody;

        private void Awake()
        {
            tether = GetComponent<Tether>();
            playerBody = GetComponent<Rigidbody2D>();
        }

        /// <summary>Centre of the target to fire at now; false when there is nothing to aim at.</summary>
        public bool TryGetAimPoint(out Vector2 aimPoint)
        {
            CollectCandidates();
            return TryChoose(playerBody.position, tether.MaxDistance, enemyCentres, grabbableCentres, out aimPoint);
        }

        /// <summary>The selection rules on plain centre lists (see the class summary).</summary>
        public static bool TryChoose(Vector2 from, float range, IReadOnlyList<Vector2> enemies,
            IReadOnlyList<Vector2> grabbables, out Vector2 aimPoint)
        {
            bool hasEnemy = TryClosest(from, enemies, out Vector2 enemy, out float enemyDistance);
            bool hasGrabbable = TryClosest(from, grabbables, out Vector2 grabbable, out float grabbableDistance);

            if (hasEnemy && enemyDistance <= range)
                aimPoint = enemy;
            else if (hasGrabbable && grabbableDistance <= range)
                aimPoint = grabbable;
            else if (hasEnemy)
                aimPoint = enemy;
            else if (hasGrabbable)
                aimPoint = grabbable;
            else
            {
                aimPoint = default;
                return false;
            }
            return true;
        }

        private static bool TryClosest(Vector2 from, IReadOnlyList<Vector2> centres, out Vector2 closest, out float distance)
        {
            closest = default;
            distance = float.PositiveInfinity;
            for (int i = 0; i < centres.Count; i++)
            {
                float d = Vector2.Distance(from, centres[i]);
                if (d < distance)
                {
                    distance = d;
                    closest = centres[i];
                }
            }
            return centres.Count > 0;
        }

        private void CollectCandidates()
        {
            enemyCentres.Clear();
            grabbableCentres.Clear();

            foreach (Enemy enemy in FindObjectsByType<Enemy>(FindObjectsInactive.Exclude))
                if (enemy.gameObject != gameObject)
                    enemyCentres.Add(Centre(enemy, enemy.Body));

            foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude))
            {
                if (!(behaviour is IGrabbable grabbable) || behaviour is Enemy || behaviour.gameObject == gameObject)
                    continue;
                if (behaviour.GetComponent<Enemy>() != null)
                    continue; // an enemy's own extra IGrabbable counts as the enemy
                grabbableCentres.Add(Centre(behaviour, grabbable.Body));
            }
        }

        private static Vector2 Centre(Component component, Rigidbody2D body) =>
            body != null ? body.position : (Vector2)component.transform.position;
    }
}
