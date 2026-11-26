using System;

namespace Lighthouse.Core
{
    /// <summary>
    /// Pure navigation and boat-handling maths. Formula numbers match docs/02-milestone-2-ships.md, section 6.
    /// Angles use the bearing convention: 0 = +Z (north), clockwise seen from above.
    /// </summary>
    public static class ShipMath
    {
        /// <summary>Formula 1: polar → Cartesian with the bearing convention: x = cx + r·sin β, z = cz + r·cos β.</summary>
        public static void PointOnBearing(float centerX, float centerZ, float radius, float bearingDeg, out float x, out float z)
        {
            float b = bearingDeg * BeamMath.Deg2Rad;
            x = centerX + radius * (float)Math.Sin(b);
            z = centerZ + radius * (float)Math.Cos(b);
        }

        /// <summary>
        /// Formula 3: yaw rate in degrees/second. A rudder only works when water flows past it,
        /// so authority fades out below fullRudderSpeed.
        /// </summary>
        public static float TurnRateDeg(float rudder, float maxTurnRateDeg, float forwardSpeed, float fullRudderSpeed)
        {
            float authority = Math.Clamp(Math.Abs(forwardSpeed) / Math.Max(fullRudderSpeed, 0.01f), 0f, 1f);
            return rudder * maxTurnRateDeg * authority;
        }

        /// <summary>Formula 3b: turning radius R = v / ω (ω in radians/second). Infinite when not turning.</summary>
        public static float TurningRadius(float forwardSpeed, float turnRateDeg)
        {
            float omega = Math.Abs(turnRateDeg) * BeamMath.Deg2Rad;
            return omega < 1e-5f ? float.PositiveInfinity : Math.Abs(forwardSpeed) / omega;
        }

        /// <summary>Formula 4: fraction of sideways (keel) velocity that survives one step: e^(−g·Δt).</summary>
        public static float KeepFraction(float grip, float dt) => (float)Math.Exp(-grip * dt);

        /// <summary>
        /// Formula 5: proportional (P) steering with saturation.
        /// rudder = clamp(Δψ / ψ_full, −1, 1), where Δψ is the shortest signed heading error.
        /// </summary>
        public static float RudderToward(float headingDeg, float desiredDeg, float fullRudderAngleDeg)
        {
            float error = BeamMath.DeltaAngle(headingDeg, desiredDeg);
            return Math.Clamp(error / Math.Max(fullRudderAngleDeg, 0.01f), -1f, 1f);
        }

        /// <summary>Formula 6: ease off near the destination. throttle = clamp(d / d_slow, t_min, 1).</summary>
        public static float ApproachThrottle(float distance, float slowRadius, float minThrottle)
            => Math.Clamp(distance / Math.Max(slowRadius, 0.01f), minThrottle, 1f);
    }
}
