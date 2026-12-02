using System.Collections.Generic;
using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Picks what the tether is fired at. At press time, from the player's position, with
    /// "in range" = target centre within the tether's <see cref="Tether.MaxDistance"/> (inclusive):
    /// <list type="number">
    /// <item>a grabbable enemy in range -> the closest grabbable enemy;</item>
    /// <item>else a projectile in range -> the closest projectile;</item>
    /// <item>else any grabbable (any distance) -> the closest grabbable (grabbable enemy or projectile);</item>
    /// <item>else any enemy -> the closest enemy (only non-grabbable enemies reach this rule; the base
    /// enemy is always grabbable, so this is currently unreachable while enemies exist);</item>
    /// <item>else -> the world point under the mouse cursor (Camera.main); no target only when there
    /// is no mouse or camera.</item>
    /// </list>
    /// Definitions: "enemy" = an object with an <see cref="Enemy"/> component; "grabbable enemy" =
    /// an enemy whose <see cref="IGrabbable.CanBeGrabbed"/> is true (the base enemy: always);
    /// "projectile" = an inanimate grabbable, i.e. any other <see cref="IGrabbable"/> (e.g.
    /// <see cref="InanimateGrabbable"/>) whose CanBeGrabbed is true; "grabbable" = anything the
    /// tether can grab right now (grabbable enemies and projectiles). Closest = smallest
    /// straight-line distance to the target centre (its Rigidbody2D position, else its transform).
    /// No line-of-sight check.
    /// </summary>
    [RequireComponent(typeof(Tether), typeof(Rigidbody2D))]
    public class TetherAutoAim : MonoBehaviour
    {
        private readonly List<Vector2> grabbableEnemyCentres = new List<Vector2>();
        private readonly List<Vector2> projectileCentres = new List<Vector2>();
        private readonly List<Vector2> consciousEnemyCentres = new List<Vector2>();
        private readonly List<IGrabbable> grabbableEnemies = new List<IGrabbable>();
        private readonly List<IGrabbable> projectiles = new List<IGrabbable>();
        private Tether tether;
        private Rigidbody2D playerBody;
        private Vector2? cursorOverride;

        private void Awake()
        {
            tether = GetComponent<Tether>();
            playerBody = GetComponent<Rigidbody2D>();
        }

        /// <summary>Tests only: use this point instead of the mouse cursor for the fallback; null = cursor.</summary>
        public void SetCursorOverride(Vector2? point) => cursorOverride = point;

        /// <summary>
        /// Point to fire at now: the chosen target's centre, else (nothing to grab) the cursor's world
        /// point; false only when there is neither a target nor a cursor point.
        /// </summary>
        public bool TryGetAimPoint(out Vector2 aimPoint) => TryGetAimTarget(out aimPoint, out _);

        /// <summary>
        /// Like <see cref="TryGetAimPoint"/>, also giving the chosen grabbable (grabbable enemy or
        /// projectile, rules 1-3); null for a conscious enemy (rule 4) or the cursor (rule 5).
        /// </summary>
        public bool TryGetAimTarget(out Vector2 aimPoint, out IGrabbable target)
        {
            target = null;
            CollectCandidates();
            if (TryChoose(playerBody.position, tether.MaxDistance, grabbableEnemyCentres, projectileCentres,
                    consciousEnemyCentres, out aimPoint))
            {
                target = FindAt(aimPoint, grabbableEnemyCentres, grabbableEnemies)
                         ?? FindAt(aimPoint, projectileCentres, projectiles);
                return true;
            }
            if (cursorOverride.HasValue)
            {
                aimPoint = cursorOverride.Value;
                return true;
            }
            return MouseInput.TryGetWorldPosition(Camera.main, out aimPoint);
        }

        /// <summary>
        /// Rules 1-4 (see the class summary) on plain centre lists; false = nothing to aim at (rule 5
        /// is the caller's cursor fallback).
        /// </summary>
        public static bool TryChoose(Vector2 from, float range, IReadOnlyList<Vector2> grabbableEnemies,
            IReadOnlyList<Vector2> projectiles, IReadOnlyList<Vector2> consciousEnemies, out Vector2 aimPoint)
        {
            bool hasGrabbableEnemy = TryClosest(from, grabbableEnemies, out Vector2 grabbableEnemy, out float grabbableEnemyDistance);
            bool hasProjectile = TryClosest(from, projectiles, out Vector2 projectile, out float projectileDistance);

            if (hasGrabbableEnemy && grabbableEnemyDistance <= range)
                aimPoint = grabbableEnemy;                                   // 1
            else if (hasProjectile && projectileDistance <= range)
                aimPoint = projectile;                                       // 2
            else if (hasGrabbableEnemy || hasProjectile)
                aimPoint = grabbableEnemyDistance <= projectileDistance ? grabbableEnemy : projectile; // 3
            else if (!TryClosest(from, consciousEnemies, out aimPoint, out _)) // 4
                return false;
            return true;
        }

        private static IGrabbable FindAt(Vector2 point, List<Vector2> centres, List<IGrabbable> grabbables)
        {
            for (int i = 0; i < centres.Count; i++)
                if (centres[i] == point)
                    return grabbables[i];
            return null;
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
            grabbableEnemyCentres.Clear();
            projectileCentres.Clear();
            consciousEnemyCentres.Clear();
            grabbableEnemies.Clear();
            projectiles.Clear();

            foreach (Enemy enemy in FindObjectsByType<Enemy>(FindObjectsInactive.Exclude))
            {
                if (enemy.gameObject == gameObject)
                    continue;
                if (enemy.CanBeGrabbed)
                {
                    grabbableEnemyCentres.Add(Centre(enemy, enemy.Body));
                    grabbableEnemies.Add(enemy);
                }
                else
                    consciousEnemyCentres.Add(Centre(enemy, enemy.Body));
            }

            foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude))
            {
                if (!(behaviour is IGrabbable grabbable) || behaviour is Enemy || behaviour.gameObject == gameObject)
                    continue;
                if (behaviour.GetComponent<Enemy>() != null)
                    continue; // an enemy's own extra IGrabbable counts as the enemy
                if (grabbable.CanBeGrabbed)
                {
                    projectileCentres.Add(Centre(behaviour, grabbable.Body));
                    projectiles.Add(grabbable);
                }
            }
        }

        private static Vector2 Centre(Component component, Rigidbody2D body) =>
            body != null ? body.position : (Vector2)component.transform.position;
    }
}
