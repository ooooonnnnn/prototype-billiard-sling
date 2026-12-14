using System;
using UnityEngine;

namespace BilliardSling
{
    /// <summary>Something the player's body can hit while flying (body sling variation).</summary>
    public interface IBodySlingTarget
    {
        Vector2 Position { get; }
        float Radius { get; }

        /// <summary>False while dead, so the flying player ignores it.</summary>
        bool CanBeHit { get; }

        /// <summary>Launches the target along <paramref name="direction"/> first, then damages it.</summary>
        void HitByBody(Vector2 direction, float launchSpeed, float damage);
    }

    /// <summary>Shared events of the body sling variation.</summary>
    public static class BodySlingEvents
    {
        /// <summary>The player launched themselves: a new bounce chain starts.</summary>
        public static event Action FlightStarted;

        /// <summary>A launched enemy hit another enemy or a wall hard enough to count.</summary>
        public static event Action Bounced;

        public static void RaiseFlightStarted() => FlightStarted?.Invoke();
        public static void RaiseBounced() => Bounced?.Invoke();
    }
}
