using System;
using System.Collections.Generic;

namespace Lighthouse.Core
{
    /// <summary>
    /// What a captain remembers about rocks they have seen. Confidence starts at 1 when a rock is seen
    /// and fades linearly to 0 over FadeSeconds (formula 3): if you stop lighting a rock, they forget it.
    /// </summary>
    public sealed class ObstacleMemory
    {
        public sealed class Entry
        {
            public Obstacle Obstacle;
            public float Confidence;
        }

        public float FadeSeconds = 4f;
        readonly List<Entry> entries = new List<Entry>();

        public IReadOnlyList<Entry> Entries => entries;

        public void Remember(Obstacle o)
        {
            foreach (Entry e in entries)
            {
                if (e.Obstacle.Id != o.Id) continue;
                e.Confidence = 1f;
                return;
            }
            entries.Add(new Entry { Obstacle = o, Confidence = 1f });
        }

        public void Decay(float dt)
        {
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                entries[i].Confidence -= dt / FadeSeconds;
                if (entries[i].Confidence <= 0f) entries.RemoveAt(i);
            }
        }

        public bool Knows(int id)
        {
            foreach (Entry e in entries) if (e.Obstacle.Id == id) return true;
            return false;
        }
    }

    /// <summary>
    /// Formula 5: panic rises in the dark and falls in the light. At 1 the crew freezes and only
    /// recovers below 0.75 (hysteresis, so they don't flicker between frozen and moving).
    /// </summary>
    public sealed class PanicModel
    {
        public float RiseInDark = 0.10f;    // per second: about 10 s of darkness to full panic
        public float FallInLight = 0.35f;   // per second: about 3 s of light to calm down completely
        public float FearBonus = 0.15f;     // extra per second while a known rock is close ahead
        public float Value { get; private set; }
        public bool Frozen { get; private set; }
        public float Average => time > 0f ? sum / time : 0f;

        float sum, time;

        public void Update(bool lit, bool afraid, float dt)
        {
            float rate = lit ? -FallInLight : RiseInDark;
            if (afraid) rate += FearBonus;
            Value = Math.Clamp(Value + rate * dt, 0f, 1f);
            if (Value >= 1f) Frozen = true;
            else if (Frozen && Value < 0.75f) Frozen = false;
            sum += Value * dt;
            time += dt;
        }

        /// <summary>
        /// M8: a reassuring sound (the foghorn). Removes panic at once. A frozen crew starts moving again only if this
        /// brings it below the same 0.75 threshold as the light does (the hysteresis rule is unchanged).
        /// </summary>
        public void Calm(float amount)
        {
            Value = Math.Clamp(Value - amount, 0f, 1f);
            if (Frozen && Value < 0.75f) Frozen = false;
        }

        /// <summary>M7: a sudden fright (a thunderclap). Adds panic at once; can push a nervous crew over the edge.</summary>
        public void Startle(float amount)
        {
            Value = Math.Clamp(Value + amount, 0f, 1f);
            if (Value >= 1f) Frozen = true;
        }
    }

    /// <summary>
    /// The Level 2 AI captain (an ICaptain, so ShipController drives it like any other captain).
    /// Steering behaviours (docs/05, formula 4): SEEK the next route waypoint + AVOID remembered rocks
    /// + WANDER proportional to panic. It never sees rocks directly: CaptainSenses feeds it only what is
    /// lit by the beam, very close, or shown by lightning.
    /// </summary>
    public sealed class CaptainBrain : ICaptain
    {
        public float LookAhead = 10f;
        public float AvoidGain = 3f;
        public float HalfBeam = 0.6f;
        public float WanderDegrees = 40f;

        readonly float[] xs, zs;
        readonly ObstacleMemory memory = new ObstacleMemory();
        readonly PanicModel panic = new PanicModel();
        readonly float phase;
        int index;
        bool litNow;
        float currentX, currentZ;

        public CaptainBrain(float[] routeX, float[] routeZ, int seed)
        {
            xs = routeX;
            zs = routeZ;
            phase = (float)(new Random(seed).NextDouble() * Math.PI * 2.0);
        }

        public ObstacleMemory Memory => memory;
        public PanicModel Panic => panic;
        public bool IsLit => litNow;
        public int WaypointIndex => index;
        public bool OnFinalLeg => index == xs.Length - 1;

        /// <summary>Set by the senses before each decision: is my ship inside the beam right now?</summary>
        public void Perceive(bool lit) => litNow = lit;

        public void See(Obstacle o) => memory.Remember(o);

        /// <summary>M7: the current the captain feels (m/s, world x/z). Captains always know it, even in the dark.</summary>
        public void SetCurrent(float x, float z)
        {
            currentX = x;
            currentZ = z;
        }

        public ShipCommand Decide(in CaptainContext c)
        {
            float dt = c.DeltaTime;
            memory.Decay(dt);

            // Look along where the ship is actually GOING (its track), not just where the bow points: in a current
            // the ship crabs, and a rock on the track can sit outside the bow's corridor (M7).
            float h = c.HeadingDeg * BeamMath.Deg2Rad;
            float v = Math.Max(c.ForwardSpeed, 1.2f);
            float fx = (float)Math.Sin(h) * v + currentX, fz = (float)Math.Cos(h) * v + currentZ;
            float flen = (float)Math.Sqrt(fx * fx + fz * fz);
            fx /= flen;
            fz /= flen;
            float rx = fz, rz = -fx;                          // starboard of the track

            // ---- avoidance from REMEMBERED rocks only ----
            float ax = 0f, az = 0f, nearestAhead = float.MaxValue;
            foreach (ObstacleMemory.Entry e in memory.Entries)
            {
                Obstacle o = e.Obstacle;
                float ox = o.X - c.X, oz = o.Z - c.Z;
                float d = (float)Math.Sqrt(ox * ox + oz * oz);
                float clear = d - o.Radius - HalfBeam;
                float ahead = ox * fx + oz * fz;
                if (ahead < -2f || clear > LookAhead) continue;
                float lateral = ox * rx + oz * rz;            // + = rock on our starboard side
                bool inCorridor = Math.Abs(lateral) < o.Radius + HalfBeam + 2.5f;
                if (!inCorridor && clear > 2f) continue;      // passing well clear: ignore
                if (ahead > 0f) nearestAhead = Math.Min(nearestAhead, clear);
                float closeness = 1f - Math.Clamp(clear / LookAhead, 0f, 1f);
                float w = e.Confidence * closeness * closeness * AvoidGain;
                float side = lateral >= 0f ? -1f : 1f;        // steer to the side away from the rock
                ax += rx * side * w - ox / Math.Max(d, 0.01f) * w * 0.5f;
                az += rz * side * w - oz / Math.Max(d, 0.01f) * w * 0.5f;
            }

            panic.Update(litNow, nearestAhead < 5f, dt);
            if (panic.Frozen) return ShipCommand.Idle;      // the crew freezes and drifts

            // ---- seek the route ----
            float tx = xs[index] - c.X, tz = zs[index] - c.Z;
            float dist = (float)Math.Sqrt(tx * tx + tz * tz);
            if (dist < 3f && index < xs.Length - 1)
            {
                index++;
                tx = xs[index] - c.X;
                tz = zs[index] - c.Z;
                dist = (float)Math.Sqrt(tx * tx + tz * tz);
            }
            float sx = tx / Math.Max(dist, 0.01f), sz = tz / Math.Max(dist, 0.01f);

            // ---- combine, lean into the current (M7 crab angle), then wander with panic ----
            float desiredBearing = ShipMath.CrabBearing(sx + ax, sz + az, currentX, currentZ, Math.Max(c.ForwardSpeed, 1.2f));
            float wander = (float)(0.6 * Math.Sin(0.7 * c.Time + phase) + 0.4 * Math.Sin(1.9 * c.Time + 2.0 * phase));
            desiredBearing += panic.Value * WanderDegrees * wander;

            float rudder = ShipMath.RudderToward(c.HeadingDeg, desiredBearing, 30f);
            float throttle = OnFinalLeg ? ShipMath.ApproachThrottle(dist, 8f, 0.35f) : 1f;
            throttle *= 1f - 0.4f * Math.Abs(rudder);
            throttle *= 1f - 0.55f * panic.Value;
            if (nearestAhead < 3f) throttle = Math.Min(throttle, 0.45f);   // slow down to turn tighter
            return new ShipCommand(rudder, Math.Max(throttle, 0.3f));
        }
    }

    /// <summary>
    /// The captain's eyes: a fan of rays checked against the rocks (formula 2). A rock is registered only if the
    /// point where a ray hits it is lit by the beam, closer than CloseAwareness, or lightning is flashing.
    /// Shared by the game (ShipSensors) and the simulation, so both behave identically.
    /// </summary>
    public sealed class CaptainSenses
    {
        public int Rays = 7;
        public float FanDegrees = 120f;
        public float Range = 10f;
        public float CloseAwareness = 2.5f;

        /// <summary>Last scan's ray lengths (for debug drawing). Range = no hit.</summary>
        public readonly float[] RayLengths;
        /// <summary>Last scan: which rays hit something that the captain could actually see.</summary>
        public readonly bool[] RaySeen;
        /// <summary>Last scan: the Obstacle.Id each ray hit (−1 = nothing), so the game can make seen rocks glint.</summary>
        public readonly int[] RayHitIds;

        public CaptainSenses()
        {
            RayLengths = new float[Rays];
            RaySeen = new bool[Rays];
            RayHitIds = new int[Rays];
        }

        public void Scan(CaptainBrain brain, float x, float z, float headingDeg, IReadOnlyList<Obstacle> obstacles,
                         BeamSector beam, bool lightning)
        {
            brain.Perceive(lightning || beam.IsLit(x, z));
            for (int r = 0; r < Rays; r++)
            {
                float angle = headingDeg - FanDegrees * 0.5f + FanDegrees * r / (Rays - 1);
                float a = angle * BeamMath.Deg2Rad;
                float dx = (float)Math.Sin(a), dz = (float)Math.Cos(a);

                float best = Range;
                int hit = -1;
                for (int i = 0; i < obstacles.Count; i++)
                {
                    Obstacle o = obstacles[i];
                    if (SensorMath.RayCircle(x, z, dx, dz, o.X, o.Z, o.Radius, best, out float t) && t < best)
                    {
                        best = t;
                        hit = i;
                    }
                }

                RayLengths[r] = best;
                RaySeen[r] = false;
                RayHitIds[r] = hit >= 0 ? obstacles[hit].Id : -1;
                if (hit < 0) continue;
                float hx = x + dx * best, hz = z + dz * best;
                if (lightning || best < CloseAwareness || beam.IsLit(hx, hz))
                {
                    brain.See(obstacles[hit]);
                    RaySeen[r] = true;
                }
            }
        }
    }
}
