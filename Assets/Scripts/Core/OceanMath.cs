using System;

namespace Lighthouse.Core
{
    /// <summary>
    /// One Gerstner (trochoidal) wave. Direction is stored as a unit vector on the sea plane.
    /// The same formulas run in the GPU shader (Ocean.shader) and here on the CPU, so ships can
    /// float on exactly the waves you see. Formula numbers match docs/ocean-and-daylight.md, section 5.
    /// </summary>
    public readonly struct GerstnerWave
    {
        public readonly float DirX;        // unit direction the wave travels (x)
        public readonly float DirZ;        // unit direction the wave travels (z)
        public readonly float Steepness;   // 0..1, how sharp the crests are (sum over all waves must stay ≤ 1)
        public readonly float Wavelength;  // crest-to-crest distance in units (metres)

        public GerstnerWave(float bearingDeg, float wavelength, float steepness)
        {
            float b = bearingDeg * BeamMath.Deg2Rad;
            DirX = (float)Math.Sin(b);
            DirZ = (float)Math.Cos(b);
            Wavelength = Math.Max(wavelength, 0.01f);
            Steepness = steepness;
        }

        /// <summary>Wave number k = 2π / L.</summary>
        public float K => 2f * (float)Math.PI / Wavelength;

        /// <summary>Formula 2: deep-water dispersion, phase speed c = √(g / k). Long waves travel faster.</summary>
        public float Speed => (float)Math.Sqrt(OceanMath.Gravity / K);

        /// <summary>Formula 1: amplitude a = s / k (steepness s = k·a).</summary>
        public float Amplitude => Steepness / K;

        public float Period => Wavelength / Speed;
    }

    public static class OceanMath
    {
        public const float Gravity = 9.81f;

        /// <summary>
        /// Formula 1: Gerstner displacement of the surface point that rests at (x, z) when the sea is flat.
        /// f = k·(D·p − c·t);  offset = (Dx·a·cos f, a·sin f, Dz·a·cos f), summed over all waves.
        /// Points move in circles: they bunch up under crests (sharp) and spread out in troughs (round).
        /// </summary>
        public static void Displacement(GerstnerWave[] waves, int count, float scale, float x, float z, float t,
                                        out float dx, out float dy, out float dz)
        {
            dx = dy = dz = 0f;
            for (int i = 0; i < count; i++)
            {
                GerstnerWave w = waves[i];
                float k = w.K;
                float steep = w.Steepness * scale;
                float a = steep / k;
                float f = k * (w.DirX * x + w.DirZ * z - w.Speed * t);
                float cos = (float)Math.Cos(f);
                dx += w.DirX * a * cos;
                dy += a * (float)Math.Sin(f);
                dz += w.DirZ * a * cos;
            }
        }

        /// <summary>
        /// Formula 6: water height at a WORLD position. Gerstner moves points sideways, so the water above (x, z)
        /// came from somewhere else. Fixed-point iteration finds that source point: p ← target − offset(p).
        /// Three iterations are plenty for steepness sums well below 1.
        /// </summary>
        public static float HeightAt(GerstnerWave[] waves, int count, float scale, float x, float z, float t, int iterations = 3)
        {
            float px = x, pz = z;
            for (int i = 0; i < iterations; i++)
            {
                Displacement(waves, count, scale, px, pz, t, out float ox, out _, out float oz);
                px = x - ox;
                pz = z - oz;
            }
            Displacement(waves, count, scale, px, pz, t, out _, out float height, out _);
            return height;
        }

        /// <summary>Largest possible crest height: Σ a_i (all waves peaking at the same spot).</summary>
        public static float AmplitudeSum(GerstnerWave[] waves, int count, float scale)
        {
            float sum = 0f;
            for (int i = 0; i < count; i++) sum += waves[i].Amplitude * scale;
            return sum;
        }

        /// <summary>Formula 5: Schlick's approximation of Fresnel reflectance for water (F0 = 0.02).</summary>
        public static float Fresnel(float cosViewAngle, float f0 = 0.02f)
        {
            float m = 1f - Math.Clamp(cosViewAngle, 0f, 1f);
            return f0 + (1f - f0) * m * m * m * m * m;
        }

        /// <summary>Formula 8: mesh warp, dense in the middle and coarse at the edges. s in [−1, 1] → W·(a·s + (1 − a)·s³).</summary>
        public static float Warp(float s, float extent, float centerDensity)
            => extent * (centerDensity * s + (1f - centerDensity) * s * s * s);
    }
}
