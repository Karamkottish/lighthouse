using System;
using System.Collections.Generic;
using System.Numerics;

namespace Lighthouse.Core
{
    /// <summary>How rough one night is (docs/06-m7-the-storm.md). All plain data, chosen by StormPlan.</summary>
    public sealed class StormSettings
    {
        public int Night;
        /// <summary>Rain particles per second (the M1 rain system holds at most 1500).</summary>
        public float RainRate;
        /// <summary>Surface current in m/s (1 unit = 1 m). Pushes every ship, and a frozen crew drifts with it.</summary>
        public float CurrentSpeed;
        /// <summary>Bearing the water flows TOWARDS (0 = north, 90 = east). Always across the ships' north→south route.</summary>
        public float CurrentBearing;
        /// <summary>Average seconds between lightning strikes. 0 = no lightning tonight.</summary>
        public float LightningMeanGap;
        /// <summary>Multiplier on the ocean's wave steepness (OceanSurface.WaveScale). 1 = calm bay.</summary>
        public float WaveScale;
        /// <summary>Gust phase, so two nights with the same strength still feel different.</summary>
        public float Phase;

        public bool HasLightning => LightningMeanGap > 0f;

        /// <summary>One line for the HUD, e.g. "Rain · current 0.45 m/s → W · lightning".</summary>
        public string Describe()
        {
            string rain = RainRate >= 1300f ? "Heavy rain" : RainRate >= 900f ? "Rain" : "Light rain";
            string current = CurrentSpeed > 0.01f ? $" · current {CurrentSpeed:0.00} m/s → {Compass(CurrentBearing)}" : "";
            string bolt = HasLightning ? " · lightning" : "";
            return rain + current + bolt;
        }

        public static string Compass(float bearingDeg)
        {
            string[] names = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            float b = ((bearingDeg % 360f) + 360f) % 360f;
            int i = (int)Math.Floor((b + 22.5f) / 45f) % 8;
            return names[i];
        }
    }

    /// <summary>The storm's difficulty curve, night by night (docs/game-design.md "Progression: nights").</summary>
    public static class StormPlan
    {
        public static StormSettings For(int night, int seed)
        {
            night = Math.Max(1, night);
            var rng = new Random(seed ^ 0x5A17);
            var s = new StormSettings
            {
                Night = night,
                // Across the route: towards the east (70–110°) or the west (250–290°).
                CurrentBearing = (rng.Next(2) == 0 ? 90f : 270f) + (float)(rng.NextDouble() * 40.0 - 20.0),
                Phase = (float)(rng.NextDouble() * Math.PI * 2.0),
            };
            switch (night)
            {
                case 1: s.RainRate = 500f; s.CurrentSpeed = 0f; s.LightningMeanGap = 0f; s.WaveScale = 1.10f; break;
                case 2: s.RainRate = 800f; s.CurrentSpeed = 0.15f; s.LightningMeanGap = 0f; s.WaveScale = 1.20f; break;
                case 3: s.RainRate = 1000f; s.CurrentSpeed = 0.25f; s.LightningMeanGap = 0f; s.WaveScale = 1.35f; break;
                case 4: s.RainRate = 1200f; s.CurrentSpeed = 0.30f; s.LightningMeanGap = 22f; s.WaveScale = 1.45f; break;
                default:
                    int extra = night - 4;
                    s.RainRate = 1400f;
                    s.CurrentSpeed = Math.Min(0.45f, 0.30f + 0.03f * extra);
                    s.LightningMeanGap = Math.Max(10f, 22f - 3f * extra);
                    s.WaveScale = Math.Min(1.70f, 1.45f + 0.05f * extra);
                    break;
            }
            return s;
        }
    }

    /// <summary>
    /// Formula 3: gusts. The current is never perfectly steady: its speed breathes with two slow sines
    /// (±25% at most) and its direction swings ±10°. Smooth, deterministic, and it never repeats exactly.
    /// </summary>
    public static class StormCurrent
    {
        public static void At(StormSettings s, float time, out float x, out float z)
        {
            if (s == null || s.CurrentSpeed <= 0f) { x = 0f; z = 0f; return; }
            float gust = 1f + 0.17f * (float)Math.Sin(0.27f * time + s.Phase) + 0.08f * (float)Math.Sin(0.83f * time + 2f * s.Phase);
            float bearing = s.CurrentBearing + 10f * (float)Math.Sin(0.11f * time + 3f * s.Phase);
            float speed = s.CurrentSpeed * gust;
            float b = bearing * BeamMath.Deg2Rad;
            x = speed * (float)Math.Sin(b);
            z = speed * (float)Math.Cos(b);
        }
    }

    /// <summary>One lightning strike: a few return strokes, where it hit, and when its thunder arrives.</summary>
    public sealed class LightningStrike
    {
        public float Time;            // storm clock when the first stroke flashed
        public float[] StrokeOffsets; // seconds after Time
        public float[] StrokeStrengths;
        public float Bearing;         // where on the horizon (from the lighthouse)
        public float DistanceKm;
        public int BoltSeed;

        /// <summary>Formula 6: sound travels 343 m/s, so thunder comes ≈ 3 s per km later.</summary>
        public float ThunderDelay => DistanceKm * 1000f / LightningSchedule.SpeedOfSound;

        /// <summary>0 for the farthest strikes, 1 for the closest ones.</summary>
        public float Closeness => Math.Clamp(1f - (DistanceKm - LightningSchedule.MinKm) / (LightningSchedule.MaxKm - LightningSchedule.MinKm), 0f, 1f);
    }

    /// <summary>
    /// Formulas 4–6: when lightning strikes (a Poisson process), how bright the flash is (stacked exponential strokes),
    /// whether captains can see by it right now, and when the thunder rolls in.
    /// Deterministic for a seed, so the simulation and the game agree.
    /// </summary>
    public sealed class LightningSchedule
    {
        public const float SpeedOfSound = 343f;
        public const float MinKm = 0.5f, MaxKm = 3f;
        /// <summary>Each stroke's glow dies as e^(−t/τ).</summary>
        public const float StrokeTau = 0.15f;
        /// <summary>Captains see every rock for this long after a strike (the flash plus its afterimage).</summary>
        public const float RevealSeconds = 0.5f;
        public const float MinGap = 4f;
        public const float FirstStrikeNotBefore = 8f;

        readonly StormSettings settings;
        readonly Random rng;
        readonly List<LightningStrike> pendingThunder = new List<LightningStrike>();
        float nextStrike;

        public LightningSchedule(StormSettings settings, int seed)
        {
            this.settings = settings;
            rng = new Random(seed ^ 0x11E7);
            nextStrike = settings.HasLightning ? FirstStrikeNotBefore + NextGap() : float.MaxValue;
        }

        public LightningStrike Last { get; private set; }

        /// <summary>
        /// Formula 4: gaps between independent random events with an average rate λ are exponential:
        /// Δt = −ln(1 − u) / λ = −ln(1 − u) · meanGap, for u uniform in [0, 1). Clamped to MinGap so strikes don't stack.
        /// </summary>
        float NextGap()
        {
            double u = rng.NextDouble();
            return Math.Max(MinGap, (float)(-Math.Log(1.0 - u) * settings.LightningMeanGap));
        }

        /// <summary>Testing aid: make the next Tick strike (even on a night without lightning).</summary>
        public void StrikeNow(float now) => nextStrike = now;

        /// <summary>Advance to storm time `now`. Returns a new strike if one starts this step, else null.</summary>
        public LightningStrike Tick(float now)
        {
            if (now < nextStrike) return null;
            var s = new LightningStrike
            {
                Time = now,
                Bearing = (float)(rng.NextDouble() * 150.0 - 75.0),    // somewhere over the northern sea
                DistanceKm = MinKm + (float)rng.NextDouble() * (MaxKm - MinKm),
                BoltSeed = rng.Next(),
            };
            int strokes = 2 + rng.Next(3);                               // 2–4 return strokes
            s.StrokeOffsets = new float[strokes];
            s.StrokeStrengths = new float[strokes];
            float t = 0f;
            for (int i = 0; i < strokes; i++)
            {
                s.StrokeOffsets[i] = t;
                s.StrokeStrengths[i] = i == 0 ? 1f : 0.5f + (float)rng.NextDouble() * 0.4f;
                t += 0.06f + (float)rng.NextDouble() * 0.10f;
            }
            Last = s;
            pendingThunder.Add(s);
            nextStrike = now + NextGap();
            return s;
        }

        /// <summary>
        /// Formula 5: flash brightness b(t) = min(1, Σ sᵢ · e^(−(t − tᵢ)/τ)) over the strokes that have started.
        /// </summary>
        public float Brightness(float now)
        {
            LightningStrike s = Last;
            if (s == null) return 0f;
            float local = now - s.Time;
            if (local < 0f || local > 2f) return 0f;
            float b = 0f;
            for (int i = 0; i < s.StrokeOffsets.Length; i++)
            {
                float dt = local - s.StrokeOffsets[i];
                if (dt >= 0f) b += s.StrokeStrengths[i] * (float)Math.Exp(-dt / StrokeTau);
            }
            return Math.Min(1f, b);
        }

        /// <summary>Can captains see every rock right now? True for RevealSeconds after a strike.</summary>
        public bool Revealing(float now) => Last != null && now >= Last.Time && now - Last.Time < RevealSeconds;

        /// <summary>Returns a strike whose thunder arrives by `now` (call until it returns null).</summary>
        public LightningStrike PopThunder(float now)
        {
            for (int i = 0; i < pendingThunder.Count; i++)
            {
                LightningStrike s = pendingThunder[i];
                if (now < s.Time + s.ThunderDelay) continue;
                pendingThunder.RemoveAt(i);
                return s;
            }
            return null;
        }

        /// <summary>Formula 6b: how hard a thunderclap shakes the camera (0..1 trauma) and startles crews (panic added).</summary>
        public static float ThunderTrauma(LightningStrike s) => 0.15f + 0.45f * s.Closeness * s.Closeness;
        public static float ThunderStartle(LightningStrike s) => 0.12f * s.Closeness;
    }

    /// <summary>
    /// Formula 7: a lightning bolt by midpoint displacement. Start with one straight segment; split every segment at
    /// its midpoint and push the midpoint sideways by a random amount; halve the push each level. n levels give 2ⁿ + 1 points.
    /// A couple of shorter branches fork off the upper part. Coordinates are world units, y up.
    /// </summary>
    public static class LightningBolt
    {
        public static List<Vector3[]> Generate(int seed, Vector3 top, Vector3 bottom, int levels = 6, float roughness = 0.18f, int maxBranches = 2)
        {
            var rng = new Random(seed);
            var result = new List<Vector3[]>();
            Vector3[] main = Channel(rng, top, bottom, levels, roughness);
            result.Add(main);

            int branches = rng.Next(maxBranches + 1);
            float length = Vector3.Distance(top, bottom);
            for (int b = 0; b < branches; b++)
            {
                // Fork from the upper 15–60% of the channel, heading down and outwards.
                int from = (int)(main.Length * (0.15 + rng.NextDouble() * 0.45));
                Vector3 start = main[Math.Clamp(from, 1, main.Length - 2)];
                float side = rng.Next(2) == 0 ? -1f : 1f;
                float branchLength = length * (0.25f + (float)rng.NextDouble() * 0.2f);
                var dir = Vector3.Normalize(new Vector3(side * (0.5f + (float)rng.NextDouble() * 0.5f), -1f, (float)rng.NextDouble() * 0.6f - 0.3f));
                result.Add(Channel(rng, start, start + dir * branchLength, levels - 2, roughness * 1.2f));
            }
            return result;
        }

        static Vector3[] Channel(Random rng, Vector3 a, Vector3 b, int levels, float roughness)
        {
            var points = new List<Vector3> { a, b };
            float offset = roughness * Vector3.Distance(a, b);
            for (int level = 0; level < levels; level++)
            {
                var next = new List<Vector3>(points.Count * 2);
                for (int i = 0; i < points.Count - 1; i++)
                {
                    Vector3 p = points[i], q = points[i + 1];
                    Vector3 mid = (p + q) * 0.5f;
                    // Sideways (x, z) jitter mostly; a little along y so the steps aren't evenly spaced.
                    mid += new Vector3(Signed(rng) * offset, Signed(rng) * offset * 0.25f, Signed(rng) * offset * 0.6f);
                    next.Add(p);
                    next.Add(mid);
                }
                next.Add(points[points.Count - 1]);
                points = next;
                offset *= 0.5f;
            }
            return points.ToArray();
        }

        static float Signed(Random rng) => (float)(rng.NextDouble() * 2.0 - 1.0);
    }
}
