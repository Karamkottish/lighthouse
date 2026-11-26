using System;
using System.Collections.Generic;
using System.Numerics;

namespace Lighthouse.Core
{
    public sealed class NightSettings
    {
        public int Night;
        public int ShipCount;
        public int MaxAtOnce;
        public int RockCount;
        public float FogDensity;
        public float SpawnInterval;
        public int HullTokens = 3;
        public int Seed;
    }

    /// <summary>The Level 2 difficulty curve (docs/game-design.md, "Progression: nights").</summary>
    public static class NightPlan
    {
        public static NightSettings For(int night, int seed)
        {
            night = Math.Max(1, night);
            var s = new NightSettings { Night = night, Seed = seed ^ (night * 104729) };
            switch (night)
            {
                case 1: s.ShipCount = 4; s.MaxAtOnce = 1; s.RockCount = 6; s.FogDensity = 0.016f; s.SpawnInterval = 14f; break;
                case 2: s.ShipCount = 6; s.MaxAtOnce = 2; s.RockCount = 9; s.FogDensity = 0.018f; s.SpawnInterval = 12f; break;
                case 3: s.ShipCount = 8; s.MaxAtOnce = 2; s.RockCount = 12; s.FogDensity = 0.020f; s.SpawnInterval = 11f; break;
                case 4: s.ShipCount = 10; s.MaxAtOnce = 3; s.RockCount = 14; s.FogDensity = 0.022f; s.SpawnInterval = 10f; break;
                default:
                    int extra = night - 4;
                    s.ShipCount = 10 + 2 * extra;
                    s.MaxAtOnce = Math.Min(5, 3 + extra / 2);
                    s.RockCount = Math.Min(22, 14 + 2 * extra);
                    s.FogDensity = Math.Min(0.03f, 0.022f + 0.002f * extra);
                    s.SpawnInterval = Math.Max(7f, 10f - 0.5f * extra);
                    break;
            }
            return s;
        }
    }

    /// <summary>Formula 9: Level 2 scoring. Money goes into the same purse as Level 1 (the shop works for both).</summary>
    public sealed class NightScore
    {
        public const int SavedReward = 100;
        public const int CalmBonus = 50;
        public const int CloseCallBonus = 25;
        public const float CalmThreshold = 0.3f;
        public const float CloseCallDistance = 1.5f;

        public int Saved { get; private set; }
        public int Wrecked { get; private set; }
        public int Earned { get; private set; }

        /// <summary>A ship docked. Returns the reward (also added to Earned).</summary>
        public int Dock(float averagePanic, float minClearance)
        {
            int reward = SavedReward;
            if (averagePanic < CalmThreshold) reward += CalmBonus;
            if (minClearance < CloseCallDistance) reward += CloseCallBonus;
            Saved++;
            Earned += reward;
            return reward;
        }

        public void Wreck() => Wrecked++;

        /// <summary>End of night: a perfect night (no wrecks) earns half again on top (×1.5 total).</summary>
        public int PerfectBonus(bool nightWon) => nightWon && Wrecked == 0 ? Earned / 2 : 0;
    }

    public readonly struct RockSpec
    {
        public readonly float X, Z, Radius;
        public readonly int Seed;

        public RockSpec(float x, float z, float radius, int seed)
        {
            X = x; Z = z; Radius = radius; Seed = seed;
        }

        public Obstacle ToObstacle(int id) => new Obstacle(id, X, Z, Radius);
    }

    /// <summary>
    /// Formula 8: places rocks by rejection sampling, keeping them out of the harbor channel, away from the island
    /// and the spawn arc, and at least MinGap apart edge to edge, so there is always a way through.
    /// </summary>
    public static class RockFieldGenerator
    {
        public const float MinGap = 5f;

        static readonly float[] CorridorX = { -13f, -12f, -12f };
        static readonly float[] CorridorZ = { 8f, -6f, -17f };

        public static List<RockSpec> Generate(int seed, int count)
        {
            var rng = new Random(seed);
            var rocks = new List<RockSpec>();
            for (int tries = 0; tries < 4000 && rocks.Count < count; tries++)
            {
                float r = 0.8f + (float)rng.NextDouble() * 1.2f;
                float x = -34f + (float)rng.NextDouble() * 68f;
                float z = -2f + (float)rng.NextDouble() * 42f;

                if (x * x + z * z < 9.5f * 9.5f) continue;                       // keep clear of the island
                if (x * x + z * z > 40f * 40f) continue;                         // ships spawn at 48: give them room
                if (DistanceToCorridor(x, z) < 4.5f + r) continue;                // the harbor channel stays open
                bool ok = true;
                foreach (RockSpec o in rocks)
                {
                    float dx = o.X - x, dz = o.Z - z;
                    if (Math.Sqrt(dx * dx + dz * dz) < o.Radius + r + MinGap) { ok = false; break; }
                }
                if (ok) rocks.Add(new RockSpec(x, z, r, rng.Next()));
            }
            return rocks;
        }

        static float DistanceToCorridor(float x, float z)
        {
            float best = float.MaxValue;
            for (int i = 0; i < CorridorX.Length - 1; i++)
            {
                float ax = CorridorX[i], az = CorridorZ[i], bx = CorridorX[i + 1], bz = CorridorZ[i + 1];
                float sx = bx - ax, sz = bz - az;
                float u = Math.Clamp(((x - ax) * sx + (z - az) * sz) / (sx * sx + sz * sz), 0f, 1f);
                float ex = ax + u * sx - x, ez = az + u * sz - z;
                best = Math.Min(best, (float)Math.Sqrt(ex * ex + ez * ez));
            }
            return best;
        }
    }

    /// <summary>
    /// Formula 7: a low-poly rock. An icosahedron subdivided once (80 faces), each vertex pushed in or out by a
    /// seeded amount, squashed vertically and sunk into the sea. Every face gets its own vertices: flat shading, crisp facets.
    /// </summary>
    public static class RockMesh
    {
        public static MeshData Build(int seed, float radius)
        {
            var rng = new Random(seed);
            List<Vector3> verts;
            List<int[]> faces;
            Icosphere(out verts, out faces);

            var jitter = new float[verts.Count];
            for (int i = 0; i < jitter.Length; i++) jitter[i] = 0.72f + (float)rng.NextDouble() * 0.5f;
            float squash = 0.55f + (float)rng.NextDouble() * 0.3f;
            float yaw = (float)(rng.NextDouble() * Math.PI * 2.0);
            var rot = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);

            Vector3 P(int i)
            {
                Vector3 v = verts[i] * jitter[i] * radius;
                v = new Vector3(v.X, v.Y * squash * 1.4f - radius * 0.25f, v.Z);   // squashed, sunk a little
                return Vector3.Transform(v, rot);
            }

            var m = new MeshData();
            foreach (int[] f in faces)
            {
                Vector3 a = P(f[0]), b = P(f[1]), c = P(f[2]);
                if (a.Y < -radius && b.Y < -radius && c.Y < -radius) continue;   // deep underwater: nobody sees it
                Vector3 centre = (a + b + c) / 3f;
                m.Tri(m.AddVertex(a), m.AddVertex(b), m.AddVertex(c), ShipPaint.Rock, centre);
            }
            return m;
        }

        static void Icosphere(out List<Vector3> verts, out List<int[]> faces)
        {
            float t = (1f + (float)Math.Sqrt(5.0)) / 2f;
            verts = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < verts.Count; i++) verts[i] = Vector3.Normalize(verts[i]);
            var baseFaces = new List<int[]>
            {
                new[] { 0, 11, 5 }, new[] { 0, 5, 1 }, new[] { 0, 1, 7 }, new[] { 0, 7, 10 }, new[] { 0, 10, 11 },
                new[] { 1, 5, 9 }, new[] { 5, 11, 4 }, new[] { 11, 10, 2 }, new[] { 10, 7, 6 }, new[] { 7, 1, 8 },
                new[] { 3, 9, 4 }, new[] { 3, 4, 2 }, new[] { 3, 2, 6 }, new[] { 3, 6, 8 }, new[] { 3, 8, 9 },
                new[] { 4, 9, 5 }, new[] { 2, 4, 11 }, new[] { 6, 2, 10 }, new[] { 8, 6, 7 }, new[] { 9, 8, 1 },
            };
            // One subdivision: split each triangle into 4 and push the new midpoints onto the sphere.
            var cache = new Dictionary<long, int>();
            var vlist = verts;
            int Mid(int a, int b)
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (cache.TryGetValue(key, out int idx)) return idx;
                vlist.Add(Vector3.Normalize((vlist[a] + vlist[b]) * 0.5f));
                cache[key] = vlist.Count - 1;
                return vlist.Count - 1;
            }
            faces = new List<int[]>();
            foreach (int[] f in baseFaces)
            {
                int ab = Mid(f[0], f[1]), bc = Mid(f[1], f[2]), ca = Mid(f[2], f[0]);
                faces.Add(new[] { f[0], ab, ca });
                faces.Add(new[] { f[1], bc, ab });
                faces.Add(new[] { f[2], ca, bc });
                faces.Add(new[] { ab, bc, ca });
            }
        }
    }
}
