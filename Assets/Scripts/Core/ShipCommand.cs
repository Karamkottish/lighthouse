using System;

namespace Lighthouse.Core
{
    /// <summary>
    /// The ONLY thing a captain produces and the ONLY thing a ship consumes.
    /// A readonly struct: immutable and allocation-free, cheap to create every decision.
    /// </summary>
    public readonly struct ShipCommand
    {
        /// <summary>-1 = hard to port (left), 0 = straight, +1 = hard to starboard (right).</summary>
        public readonly float Rudder;

        /// <summary>0 = drifting, 1 = full sail. Ships in this game never reverse.</summary>
        public readonly float Throttle;

        public ShipCommand(float rudder, float throttle)
        {
            // Clamp once, at the boundary: no captain (test, AI, panicking AI) can send nonsense.
            Rudder = Math.Clamp(rudder, -1f, 1f);
            Throttle = Math.Clamp(throttle, 0f, 1f);
        }

        public static ShipCommand Idle => new ShipCommand(0f, 0f);

        public override string ToString() => $"(rudder {Rudder:F2}, throttle {Throttle:F2})";
    }
}
