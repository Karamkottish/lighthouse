using System;

namespace Lighthouse.Core
{
    /// <summary>
    /// The lit area of the beam on the sea: a circular sector (origin, direction, spread, reach).
    /// This is the gameplay truth for "can a captain see this?" (docs/05, formula 1).
    /// </summary>
    public readonly struct BeamSector
    {
        public readonly float X, Z;
        public readonly float BearingDeg, SpreadDeg, Reach;
        readonly float dirX, dirZ, cosHalf;

        public BeamSector(float x, float z, float bearingDeg, float spreadDeg, float reach)
        {
            X = x; Z = z; BearingDeg = bearingDeg; SpreadDeg = spreadDeg; Reach = reach;
            float b = bearingDeg * BeamMath.Deg2Rad;
            dirX = (float)Math.Sin(b);
            dirZ = (float)Math.Cos(b);
            cosHalf = (float)Math.Cos(spreadDeg * 0.5f * BeamMath.Deg2Rad);
        }

        public static BeamSector Dark => new BeamSector(0f, 0f, 0f, 1f, 0f);

        /// <summary>Formula 1: lit ⇔ distance ≤ R and the angle to the beam axis ≤ θ/2, i.e. cos(angle) ≥ cos(θ/2).</summary>
        public bool IsLit(float px, float pz)
        {
            float dx = px - X, dz = pz - Z;
            float d2 = dx * dx + dz * dz;
            if (d2 > Reach * Reach) return false;
            if (d2 < 1e-6f) return true;
            float d = (float)Math.Sqrt(d2);
            return (dx * dirX + dz * dirZ) / d >= cosHalf;   // dot of unit vectors = cos(angle), no acos needed
        }
    }

    /// <summary>A round obstacle on the sea plane (a rock, or the island).</summary>
    public readonly struct Obstacle
    {
        public readonly int Id;
        public readonly float X, Z, Radius;

        public Obstacle(int id, float x, float z, float radius)
        {
            Id = id; X = x; Z = z; Radius = radius;
        }
    }

    public static class SensorMath
    {
        /// <summary>
        /// Formula 2: ray o + t·d (d unit) against a circle (c, r). Solve |o + t·d − c|² = r²:
        /// t = −b − √(b² − k), with b = d·(o − c) and k = |o − c|² − r². Returns the nearest hit in [0, maxDist].
        /// </summary>
        public static bool RayCircle(float ox, float oz, float dx, float dz, float cx, float cz, float r, float maxDist, out float t)
        {
            t = 0f;
            float mx = ox - cx, mz = oz - cz;
            float b = mx * dx + mz * dz;
            float k = mx * mx + mz * mz - r * r;
            if (k > 0f && b > 0f) return false;          // outside the circle and pointing away
            float disc = b * b - k;
            if (disc < 0f) return false;                 // the ray misses
            t = -b - (float)Math.Sqrt(disc);
            if (t < 0f) t = 0f;                          // starting inside the circle
            return t <= maxDist;
        }

        /// <summary>Closest distance between a ship's hull (a segment ± length/2 along its heading) and a circle's edge.</summary>
        public static float HullClearance(float x, float z, float headingDeg, float length, float beam, Obstacle o)
        {
            float h = headingDeg * BeamMath.Deg2Rad;
            float fx = (float)Math.Sin(h), fz = (float)Math.Cos(h);
            float ax = x - fx * length * 0.5f, az = z - fz * length * 0.5f;
            float bx = x + fx * length * 0.5f, bz = z + fz * length * 0.5f;
            float sx = bx - ax, sz = bz - az;
            float u = Math.Clamp(((o.X - ax) * sx + (o.Z - az) * sz) / (sx * sx + sz * sz + 1e-9f), 0f, 1f);
            float ex = ax + u * sx - o.X, ez = az + u * sz - o.Z;
            return (float)Math.Sqrt(ex * ex + ez * ez) - o.Radius - beam * 0.5f;
        }
    }
}
