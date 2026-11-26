using System;

namespace Lighthouse.Core
{
    /// <summary>
    /// M2 test captain: follows a fixed route of waypoints (offing → harbor approach → berth).
    /// It is blind: it ignores rocks and the beam completely. M5 replaces it with the AI captain,
    /// and the ship won't notice because both implement ICaptain.
    /// </summary>
    public sealed class WaypointCaptain : ICaptain
    {
        readonly float[] xs;
        readonly float[] zs;
        readonly float arriveRadius;
        readonly float fullRudderAngle;
        readonly float slowRadius;
        readonly float minThrottle;
        readonly float turnSlowdown;
        readonly bool stopAtEnd;
        readonly float stopRadius;
        int index;

        public int WaypointIndex => index;
        public int WaypointCount => xs.Length;

        /// <param name="xs">Waypoint x coordinates (same length as zs, at least 1).</param>
        /// <param name="zs">Waypoint z coordinates.</param>
        /// <param name="arriveRadius">Switch to the next waypoint inside this distance.</param>
        /// <param name="fullRudderAngle">Heading error that gives full rudder (formula 5).</param>
        /// <param name="slowRadius">Start easing off this far from the LAST waypoint (formula 6).</param>
        /// <param name="minThrottle">Never slower than this, or the rudder stops working (formula 3).</param>
        /// <param name="turnSlowdown">Throttle multiplier 1 − k·|rudder|: slow down in turns for a tighter radius.</param>
        /// <param name="stopAtEnd">Hold position at the last waypoint (e.g. an inspection buoy) instead of sailing through it.</param>
        /// <param name="stopRadius">With stopAtEnd: cut the engine inside this distance and drift to a halt.</param>
        public WaypointCaptain(float[] xs, float[] zs, float arriveRadius = 3f, float fullRudderAngle = 30f,
                               float slowRadius = 8f, float minThrottle = 0.35f, float turnSlowdown = 0.4f,
                               bool stopAtEnd = false, float stopRadius = 1.8f)
        {
            this.stopAtEnd = stopAtEnd;
            this.stopRadius = stopRadius;
            if (xs == null || zs == null || xs.Length == 0 || xs.Length != zs.Length)
                throw new ArgumentException("Need at least one waypoint, with matching x and z arrays.");
            this.xs = xs;
            this.zs = zs;
            this.arriveRadius = arriveRadius;
            this.fullRudderAngle = fullRudderAngle;
            this.slowRadius = slowRadius;
            this.minThrottle = minThrottle;
            this.turnSlowdown = turnSlowdown;
        }

        public ShipCommand Decide(in CaptainContext c)
        {
            float dx = xs[index] - c.X;
            float dz = zs[index] - c.Z;
            float dist = (float)Math.Sqrt(dx * dx + dz * dz);

            // Reached an intermediate waypoint? Aim for the next one.
            if (dist < arriveRadius && index < xs.Length - 1)
            {
                index++;
                dx = xs[index] - c.X;
                dz = zs[index] - c.Z;
                dist = (float)Math.Sqrt(dx * dx + dz * dz);
            }

            float desired = BeamMath.BearingDeg(dx, dz);
            float rudder = ShipMath.RudderToward(c.HeadingDeg, desired, fullRudderAngle);

            bool finalLeg = index == xs.Length - 1;

            if (finalLeg && stopAtEnd)
            {
                // Anchoring: ease the throttle down to zero and let water drag stop the ship.
                if (dist < stopRadius) return ShipCommand.Idle;
                float hold = Math.Clamp((dist - stopRadius) / slowRadius, 0f, 1f) * (1f - turnSlowdown * Math.Abs(rudder));
                return new ShipCommand(rudder, hold);
            }

            float throttle = finalLeg ? ShipMath.ApproachThrottle(dist, slowRadius, minThrottle) : 1f;
            throttle *= 1f - turnSlowdown * Math.Abs(rudder);
            throttle = Math.Max(throttle, minThrottle);

            return new ShipCommand(rudder, throttle);
        }
    }
}
