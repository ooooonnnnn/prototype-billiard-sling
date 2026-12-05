using UnityEngine;
using UnityEngine.InputSystem;

namespace BilliardSling
{
    /// <summary>
    /// Slow-motion ability. RMB press while available: Time.timeScale drops to the settings' factor at once,
    /// stays there for slowDuration, fades linearly back to 1 over fadeBackDuration, then the cooldown runs.
    /// Presses while active or cooling down are ignored. All timers use real (unscaled) time.
    /// Time.fixedDeltaTime is scaled with the time scale (relative to the fixed timestep found on Awake) so
    /// physics stays smooth, and is restored exactly when time is back to normal and on disable/destroy.
    /// The optional indicator object ("slow-mo available" text) is active only while the ability is available.
    /// </summary>
    public class SlowMotion : MonoBehaviour
    {
        public enum Phase { Available, Slow, FadingBack, Cooldown }

        [SerializeField] private SlowMotionSettings settings;
        [Tooltip("Shown only while the ability can be used (the \"slow-mo available\" text).")]
        [SerializeField] private GameObject availableIndicator;

        private float defaultFixedDeltaTime;
        private float phaseStart; // Time.unscaledTime when the current phase began

        public Phase State { get; private set; } = Phase.Available;
        public bool IsAvailable => State == Phase.Available;

        public SlowMotionSettings Settings { get => settings; set => settings = value; }

        public GameObject AvailableIndicator
        {
            get => availableIndicator;
            set { availableIndicator = value; UpdateIndicator(); }
        }

        private void Awake()
        {
            defaultFixedDeltaTime = Time.fixedDeltaTime;
            UpdateIndicator();
        }

        private void OnDisable()
        {
            if (State != Phase.Available)
                RestoreTime();
            State = Phase.Available;
            UpdateIndicator();
        }

        private void OnDestroy()
        {
            if (State != Phase.Available)
                RestoreTime();
        }

        /// <summary>Starts the slow motion if it is available. Returns whether it started.</summary>
        public bool TryActivate()
        {
            if (!isActiveAndEnabled || !IsAvailable || settings == null)
                return false;
            Enter(Phase.Slow);
            SetTimeScale(settings.slowTimeScale);
            return true;
        }

        private void Update()
        {
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.wasPressedThisFrame)
                TryActivate();
            Tick();
        }

        private void Tick()
        {
            if (settings == null || State == Phase.Available)
                return;

            float elapsed = Time.unscaledTime - phaseStart;
            switch (State)
            {
                case Phase.Slow:
                    if (elapsed >= settings.slowDuration)
                    {
                        Enter(Phase.FadingBack, phaseStart + settings.slowDuration);
                        Tick();
                    }
                    break;
                case Phase.FadingBack:
                    if (elapsed >= settings.fadeBackDuration)
                    {
                        RestoreTime();
                        Enter(Phase.Cooldown, phaseStart + settings.fadeBackDuration);
                        Tick();
                    }
                    else
                    {
                        SetTimeScale(Mathf.Lerp(settings.slowTimeScale, 1f, elapsed / settings.fadeBackDuration));
                    }
                    break;
                case Phase.Cooldown:
                    if (elapsed >= settings.cooldown)
                        Enter(Phase.Available);
                    break;
            }
        }

        private void Enter(Phase phase, float? start = null)
        {
            State = phase;
            phaseStart = start ?? Time.unscaledTime;
            UpdateIndicator();
        }

        private void SetTimeScale(float scale)
        {
            Time.timeScale = scale;
            Time.fixedDeltaTime = defaultFixedDeltaTime * scale;
        }

        private void RestoreTime()
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = defaultFixedDeltaTime;
        }

        private void UpdateIndicator()
        {
            if (availableIndicator != null && availableIndicator.activeSelf != IsAvailable)
                availableIndicator.SetActive(IsAvailable);
        }
    }
}
