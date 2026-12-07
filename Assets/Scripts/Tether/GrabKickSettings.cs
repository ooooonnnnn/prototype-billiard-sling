using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Tunables of the grab kick (see <see cref="Tether"/>): when the tether first attaches to an enemy,
    /// the enemy gets an impulse along the rope tangent closest to the player's velocity.
    /// </summary>
    [CreateAssetMenu(fileName = "GrabKickSettings", menuName = "Billiard Sling/Grab Kick Settings")]
    public class GrabKickSettings : ScriptableObject
    {
        [Tooltip("Impulse (N·s) applied to the grabbed enemy's Rigidbody2D along the chosen tangent; its velocity changes by kickImpulse / mass.")]
        [Min(0f)] public float kickImpulse = 0.3f;

        [Tooltip("Below this player speed (units/s) at grab time there is no kick (the direction is undefined).")]
        [Min(0f)] public float minPlayerSpeed = 0.1f;
    }
}
