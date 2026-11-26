using System;

namespace Lighthouse.Core
{
    /// <summary>
    /// Pure maths for aiming and focusing the lighthouse beam.
    /// No UnityEngine here (the asmdef forbids it), so every function can be unit-tested
    /// like a pure JS function. Formula numbers match docs/01-milestone-1-the-bay.md, section 6.
    ///
    /// Conventions: the sea is the plane y = planeY; yaw/bearing is in degrees,
    /// 0 = +Z (north), 90 = +X (east), clockwise seen from above (same as Unity's Y rotation).
    /// </summary>
    public static class BeamMath
    {
        public const float Deg2Rad = (float)(Math.PI / 180.0);
        public const float Rad2Deg = (float)(180.0 / Math.PI);

        /// <summary>
        /// Formula 1: intersect a ray p(t) = o + t·d with the horizontal plane y = planeY.
        /// Returns false if the ray is parallel to the plane or the plane is behind the origin.
        /// </summary>
        public static bool TryIntersectHorizontalPlane(
            float ox, float oy, float oz,
            float dx, float dy, float dz,
            float planeY, out float hitX, out float hitZ)
        {
            hitX = 0f;
            hitZ = 0f;
            if (Math.Abs(dy) < 1e-6f) return false;   // looking exactly at the horizon
            float t = (planeY - oy) / dy;
            if (t <= 0f) return false;                // the sea is behind the camera
            hitX = ox + t * dx;
            hitZ = oz + t * dz;
            return true;
        }

        /// <summary>Formula 2: bearing (yaw) from a vector on the XZ plane. atan2(x, z), not atan2(z, x)!</summary>
        public static float BearingDeg(float dx, float dz) => (float)Math.Atan2(dx, dz) * Rad2Deg;

        /// <summary>Formula 3a: signed shortest rotation from one angle to another, in (-180, 180].</summary>
        public static float DeltaAngle(float fromDeg, float toDeg)
        {
            float d = (toDeg - fromDeg) % 360f; // C# % keeps the sign of the left operand → (-360, 360)
            if (d > 180f) d -= 360f;
            else if (d <= -180f) d += 360f;
            return d;
        }

        /// <summary>
        /// Formula 3b: frame-rate independent exponential smoothing of an angle.
        /// Moves a fraction k = 1 − e^(−sharpness·dt) of the remaining shortest angle each frame.
        /// </summary>
        public static float SmoothAngle(float currentDeg, float targetDeg, float sharpness, float dt)
        {
            float k = 1f - (float)Math.Exp(-sharpness * dt);
            return currentDeg + DeltaAngle(currentDeg, targetDeg) * k;
        }

        /// <summary>
        /// Formula 4: constant light budget. A circular sector with angle θ (radians) and radius R
        /// has area A = ½·θ·R², so R = √(2A / θ). Narrow beam → long reach, wide beam → short reach.
        /// </summary>
        public static float ReachForSpread(float spreadDeg, float lightBudget)
        {
            float theta = Math.Max(spreadDeg, 1f) * Deg2Rad; // guard against divide-by-zero
            return (float)Math.Sqrt(2f * lightBudget / theta);
        }

        /// <summary>
        /// Formula 5a: inverse-square law. Illuminance E = I / d², so to get the same brightness E at the
        /// far end of the beam (distance d from the lamp) we need intensity I = E·d².
        /// </summary>
        public static float IntensityForReach(float reach, float lampHeight, float endBrightness)
        {
            float d2 = reach * reach + lampHeight * lampHeight; // Pythagoras: lamp is above the sea
            return endBrightness * d2;
        }

        /// <summary>Formula 5b: downward pitch (degrees) so a ray from height h hits the sea at horizontal distance x.</summary>
        public static float PitchToHit(float lampHeight, float horizontalDistance)
            => (float)Math.Atan2(lampHeight, Math.Max(horizontalDistance, 0.01f)) * Rad2Deg;
    }
}
