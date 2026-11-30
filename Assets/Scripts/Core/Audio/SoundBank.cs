using System;
using System.Collections.Generic;

namespace Lighthouse.Core
{
    /// <summary>
    /// Every sound in the game, as a recipe (M9, docs/09). Each method returns a SynthClip built from the Synth blocks:
    /// noise + filters for nature (sea, rain, wind, thunder), additive harmonics for horns, inharmonic partials for bells.
    /// Fixed seeds: the same sounds every run. Loops get an equal-power crossfade so they repeat without a click.
    /// </summary>
    public static class SoundBank
    {
        public const string Sea = "sea", Rain = "rain", Wind = "wind", NightPad = "night-pad";
        public const string Foghorn = "foghorn", ThunderNear = "thunder-near", ThunderFar = "thunder-far", Wreck = "wreck";
        public const string Saved = "saved", ShipHorn = "ship-horn", Click = "click", Approve = "approve", Deny = "deny";
        public const string Coin = "coin", Gull = "gull";

        /// <summary>All recipes, so the game can build one per frame (no single long freeze at start-up).</summary>
        public static Func<SynthClip>[] Recipes => new Func<SynthClip>[]
        {
            BuildClick, BuildSea, BuildRain, BuildWind, BuildNightPad,
            BuildFoghorn, () => BuildThunder(near: true), () => BuildThunder(near: false), BuildWreck,
            BuildSaved, BuildShipHorn, BuildApprove, BuildDeny, BuildCoin, BuildGull,
        };

        public static List<SynthClip> BuildAll()
        {
            var all = new List<SynthClip>();
            foreach (Func<SynthClip> recipe in Recipes) all.Add(recipe());
            return all;
        }

        static SynthClip Clip(string name, float[] samples, bool loop, float peak)
        {
            Synth.Normalize(samples, peak);
            return new SynthClip { Name = name, Samples = samples, SampleRate = Synth.Rate, Loop = loop };
        }

        // ------------------------------------------------------------------ ambience (loops)

        /// <summary>Sea: brown noise through a low-pass whose cutoff opens as each swell breaks (every 4 s).</summary>
        public static SynthClip BuildSea()
        {
            float[] s = Synth.Buffer(9f);
            var white = new Synth.Noise(11);
            var brown = new Synth.Brown();
            var lp = new Synth.OnePole(400f);
            var rumble = new Synth.OnePole(90f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Synth.Rate;
                double w = Math.Sin(Math.PI * t / 4.0);
                float swell = (float)(w * w * w * w);                       // sharp crest, long trough: a wave arriving
                lp.SetCutoff(250f + 1100f * swell);                          // brighter when it breaks
                float n = white.Next();
                float wash = lp.Low(n) * (0.25f + 0.9f * swell);
                float deep = rumble.Low(brown.Next(ref white)) * 0.8f;
                s[i] = wash + deep;
            }
            return Clip(Sea, Synth.MakeLoop(s, 1f), true, 0.8f);
        }

        /// <summary>Rain: high-passed pink noise (hiss) plus random droplet "ticks" (a Poisson rain of tiny pings).</summary>
        public static SynthClip BuildRain()
        {
            float[] s = Synth.Buffer(7f);
            var white = new Synth.Noise(23);
            var pink = new Synth.Pink();
            var hp = new Synth.OnePole(1200f);
            var drops = new Synth.Noise(29);
            for (int i = 0; i < s.Length; i++) s[i] = hp.High(pink.Next(ref white)) * 0.9f;
            int count = (int)(7f * 45f);                                     // ~45 audible droplets per second
            for (int d = 0; d < count; d++)
            {
                int start = (int)(drops.Next01() * (s.Length - 400));
                float f = 2200f + drops.Next01() * 2600f, g = 0.15f + drops.Next01() * 0.35f;
                for (int k = 0; k < 400; k++)
                {
                    float t = k / (float)Synth.Rate;
                    s[start + k] += g * Synth.Decay(t, 0.004f) * (float)Math.Sin(Synth.TwoPi * f * t);
                }
            }
            return Clip(Rain, Synth.MakeLoop(s, 1f), true, 0.8f);
        }

        /// <summary>Wind: band-passed white noise (low-pass 700 Hz, then high-pass 180 Hz) breathing in slow gusts.</summary>
        public static SynthClip BuildWind()
        {
            float[] s = Synth.Buffer(9f);
            var white = new Synth.Noise(37);
            var lp = new Synth.OnePole(700f);
            var hp = new Synth.OnePole(180f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Synth.Rate;
                float gust = 0.35f + 0.65f * (float)((0.5 + 0.5 * Math.Sin(Synth.TwoPi * t / 8.0)) * (0.7 + 0.3 * Math.Sin(Synth.TwoPi * t * 3.0 / 8.0)));
                lp.SetCutoff(450f + 650f * gust);                            // stronger gusts whistle higher
                s[i] = hp.High(lp.Low(white.Next())) * gust;
            }
            return Clip(Wind, Synth.MakeLoop(s, 1f), true, 0.8f);
        }

        /// <summary>A calm night pad: an A-minor(add 9) chord of soft sines, each voice swelling on its own slow cycle.</summary>
        public static SynthClip BuildNightPad()
        {
            float[] s = Synth.Buffer(18f);
            float[] notes = { 110f, 164.81f, 220f, 261.63f, 329.63f, 493.88f };   // A2 E3 A3 C4 E4 B4
            float[] gains = { 0.9f, 0.6f, 0.55f, 0.4f, 0.3f, 0.18f };
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Synth.Rate;
                float v = 0f;
                for (int n = 0; n < notes.Length; n++)
                {
                    float swell = 0.55f + 0.45f * (float)Math.Sin(Synth.TwoPi * t * (n + 1) / 16f + n * 1.7f);
                    float ph = Synth.TwoPi * notes[n] * t;
                    v += gains[n] * swell * ((float)Math.Sin(ph) + 0.15f * (float)Math.Sin(2f * ph));
                }
                s[i] = v;
            }
            return Clip(NightPad, Synth.MakeLoop(s, 2f), true, 0.6f);
        }

        // ------------------------------------------------------------------ one-shots

        /// <summary>
        /// The foghorn: two sawtooth tones a fifth apart (E2 + B2), slow attack, a slight wobble (vibrato), low-passed
        /// so it sounds big and far. A low fundamental carries over long distances: that's why real foghorns are low.
        /// </summary>
        public static SynthClip BuildFoghorn()
        {
            const float length = 3.2f;
            float[] s = Synth.Buffer(length);
            var lp = new Synth.OnePole(650f);
            double p1 = 0, p2 = 0;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Synth.Rate;
                float vibrato = 1f + 0.004f * (float)Math.Sin(Synth.TwoPi * 4.5f * t);
                float f1 = 82.41f * vibrato, f2 = 123.47f * vibrato;
                p1 += f1 / Synth.Rate;
                p2 += f2 / Synth.Rate;
                float tone = Synth.Saw(p1, f1, 14) + 0.6f * Synth.Saw(p2, f2, 10);
                s[i] = lp.Low(tone) * Synth.Asr(t, 0.35f, length, 0.9f);
            }
            return Clip(Foghorn, s, false, 0.9f);
        }

        /// <summary>
        /// Thunder: a rumble of brown noise through a very low filter, rolling in a few bumps. A NEAR strike starts with a
        /// sharp crack (bright noise burst); far thunder has lost its highs on the way (the air absorbs them) and swells in slowly.
        /// </summary>
        public static SynthClip BuildThunder(bool near)
        {
            float length = near ? 4.5f : 5f;
            float[] s = Synth.Buffer(length);
            var white = new Synth.Noise(near ? 41u : 43u);
            var brown = new Synth.Brown();
            var lp = new Synth.OnePole(near ? 170f : 95f);
            var crackHp = new Synth.OnePole(900f);
            float[] rolls = near ? new[] { 0.12f, 0.8f, 1.7f } : new[] { 0.5f, 1.4f, 2.6f };
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Synth.Rate;
                float bumps = 0f;
                for (int r = 0; r < rolls.Length; r++)
                {
                    float dt = t - rolls[r];
                    if (dt > 0f) bumps += Math.Min(1f, dt / 0.15f) * Synth.Decay(dt, 0.9f) * (1f - 0.2f * r);
                }
                float rumble = lp.Low(brown.Next(ref white)) * bumps * Synth.Decay(t, near ? 2.2f : 2.8f);
                float crack = near ? crackHp.High(white.Next()) * Synth.Decay(t, 0.035f) * 0.9f : 0f;
                s[i] = rumble * 3f + crack;
            }
            return Clip(near ? ThunderNear : ThunderFar, s, false, near ? 0.95f : 0.8f);
        }

        /// <summary>A wreck: a deep hull THUMP (a sine sweeping 95 → 38 Hz), a crunch of splintering bursts, then spray.</summary>
        public static SynthClip BuildWreck()
        {
            const float length = 1.8f;
            float[] s = Synth.Buffer(length);
            var white = new Synth.Noise(53);
            var crunchLp = new Synth.OnePole(2500f);
            var splashLp = new Synth.OnePole(3000f);
            var splashHp = new Synth.OnePole(500f);
            float[] bursts = { 0.02f, 0.07f, 0.11f, 0.19f, 0.26f };
            double phase = 0;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Synth.Rate;
                float f = 38f + 57f * Synth.Decay(t, 0.12f);
                phase += f / Synth.Rate;
                float thump = (float)Math.Sin(Synth.TwoPi * phase) * Synth.Decay(t, 0.18f) * 1.4f;
                float n = white.Next();
                float crunchEnv = 0f;
                foreach (float b in bursts) crunchEnv += Synth.Decay(t - b, 0.02f);
                float crunch = crunchLp.Low(n) * crunchEnv;
                float splash = splashHp.High(splashLp.Low(n)) * Synth.Asr(t, 0.15f, length, 1.2f) * 0.6f;
                s[i] = thump + crunch + splash;
            }
            return Clip(Wreck, s, false, 0.95f);
        }

        /// <summary>Ship saved: two bells a fifth apart (A5 then E6), the classic "good news" interval.</summary>
        public static SynthClip BuildSaved()
        {
            float[] s = Synth.Buffer(1.7f);
            Synth.Bell(s, 0f, 880f, 1f, 1.5f);
            Synth.Bell(s, 0.11f, 1318.5f, 0.8f, 1.5f);
            return Clip(Saved, s, false, 0.7f);
        }

        /// <summary>A ship's horn (Level 1 arrivals): D3 + F#3 (a major third, "friendly") sawtooth through a low-pass.</summary>
        public static SynthClip BuildShipHorn()
        {
            const float length = 1.4f;
            float[] s = Synth.Buffer(length);
            var lp = new Synth.OnePole(900f);
            double p1 = 0, p2 = 0;
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Synth.Rate;
                p1 += 146.83 / Synth.Rate;
                p2 += 185.0 / Synth.Rate;
                float tone = Synth.Saw(p1, 146.83f, 10) + Synth.Saw(p2, 185f, 10) * 0.8f;
                s[i] = lp.Low(tone) * Synth.Asr(t, 0.06f, length, 0.25f);
            }
            return Clip(ShipHorn, s, false, 0.85f);
        }

        /// <summary>UI click: a 1.1 kHz blip that dies in ~12 ms. Short enough to feel instant, soft enough not to annoy.</summary>
        public static SynthClip BuildClick()
        {
            float[] s = Synth.Buffer(0.05f);
            var white = new Synth.Noise(61);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Synth.Rate;
                s[i] = ((float)Math.Sin(Synth.TwoPi * 1100f * t) + 0.15f * white.Next()) * Synth.Decay(t, 0.012f) * Math.Min(1f, t / 0.001f);
            }
            return Clip(Click, s, false, 0.6f);
        }

        /// <summary>Correct decision: C6 then G6, rising (bright bells).</summary>
        public static SynthClip BuildApprove()
        {
            float[] s = Synth.Buffer(0.6f);
            Synth.Bell(s, 0f, 1046.5f, 0.9f, 0.5f);
            Synth.Bell(s, 0.07f, 1568f, 1f, 0.5f);
            return Clip(Approve, s, false, 0.6f);
        }

        /// <summary>Wrong decision: G4 then E♭4, falling, odd harmonics only (a hollow, "uh-oh" tone).</summary>
        public static SynthClip BuildDeny()
        {
            float[] s = Synth.Buffer(0.45f);
            var lp = new Synth.OnePole(1500f);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)Synth.Rate;
                float f = t < 0.16f ? 392f : 311.13f;
                float local = t < 0.16f ? t : t - 0.16f;
                float ph = Synth.TwoPi * f * t;
                float tone = (float)(Math.Sin(ph) + Math.Sin(3 * ph) / 9.0 + Math.Sin(5 * ph) / 25.0);
                s[i] = lp.Low(tone) * Synth.Asr(local, 0.01f, t < 0.16f ? 0.16f : 0.29f, 0.08f);
            }
            return Clip(Deny, s, false, 0.55f);
        }

        /// <summary>Money: two tiny high bells (B6, E7), 40 ms apart.</summary>
        public static SynthClip BuildCoin()
        {
            float[] s = Synth.Buffer(0.3f);
            Synth.Bell(s, 0f, 1975.5f, 0.8f, 0.25f);
            Synth.Bell(s, 0.04f, 2637f, 1f, 0.25f);
            return Clip(Coin, s, false, 0.5f);
        }

        /// <summary>
        /// A gull (daytime): two "kee-ow" calls. Each is a pitch sweeping DOWN exponentially (1.5 kHz → 0.95 kHz) with a fast
        /// vibrato (frequency modulation at 28 Hz) that gives the rough, squawky edge. Harmonics 1–3 make it reedy.
        /// </summary>
        public static SynthClip BuildGull()
        {
            float[] s = Synth.Buffer(1f);
            float[] starts = { 0f, 0.45f };
            float[] tops = { 1500f, 1380f };
            for (int c = 0; c < starts.Length; c++)
            {
                double phase = 0;
                int i0 = (int)(starts[c] * Synth.Rate);
                int len = (int)(0.36f * Synth.Rate);
                for (int k = 0; k < len && i0 + k < s.Length; k++)
                {
                    float t = k / (float)Synth.Rate;
                    float f = tops[c] * (float)Math.Pow(950.0 / tops[c], t / 0.36f);
                    f *= 1f + 0.06f * (float)Math.Sin(Synth.TwoPi * 28f * t);
                    phase += f / Synth.Rate;
                    float ph = Synth.TwoPi * (float)phase;
                    float tone = 0.6f * (float)Math.Sin(ph) + 0.3f * (float)Math.Sin(2 * ph) + 0.1f * (float)Math.Sin(3 * ph);
                    s[i0 + k] += tone * Synth.Asr(t, 0.03f, 0.36f, 0.2f);
                }
            }
            return Clip(Gull, s, false, 0.6f);
        }
    }
}
