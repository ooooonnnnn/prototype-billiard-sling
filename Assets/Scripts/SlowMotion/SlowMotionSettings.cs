using UnityEngine;

namespace BilliardSling
{
    /// <summary>
    /// Tunables of the slow-motion ability (see <see cref="SlowMotion"/>). All durations are real (unscaled) seconds.
    /// </summary>
    [CreateAssetMenu(fileName = "SlowMotionSettings", menuName = "Billiard Sling/Slow Motion Settings")]
    public class SlowMotionSettings : ScriptableObject
    {
        [Tooltip("Time.timeScale while slowed (e.g. 0.25 = quarter speed). Applied immediately on activation.")]
        [Range(0.01f, 1f)] public float slowTimeScale = 0.25f;

        [Tooltip("Real seconds time stays at slowTimeScale before fading back.")]
        [Min(0f)] public float slowDuration = 2f;

        [Tooltip("Real seconds to fade the time scale linearly from slowTimeScale back to 1.")]
        [Min(0f)] public float fadeBackDuration = 1f;

        [Tooltip("Real seconds after time is back to normal before the ability can be used again.")]
        [Min(0f)] public float cooldown = 5f;
    }
}
