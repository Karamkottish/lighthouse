using System;

namespace Lighthouse.Core
{
    /// <summary>A generated sound: mono samples in [-1, 1] at SampleRate. The game turns it into an AudioClip.</summary>
    public sealed class SynthClip
    {
        public string Name;
        public float[] Samples;
        public int SampleRate;
        public bool Loop;
        public float Seconds => Samples.Length / (float)SampleRate;
    }

    /// <summary>
    /// The building blocks of a tiny synthesizer (M9, docs/09). Sound is just numbers: a speaker cone's position,
    /// SampleRate times per second. Everything here is plain maths on float arrays, so it's unit-testable and identical
    /// on every platform. No audio files, no plugins.
    /// </summary>
    public static class Synth
    {
        /// <summary>
        /// Formula 1: 22,050 samples/s. By Nyquist the highest reproducible frequency is half that, 11 kHz: plenty
        /// for sea, rain, thunder and horns, and half the memory of CD quality (44.1 kHz).
        /// </summary>
        public const int Rate = 22050;
        public const float TwoPi = (float)(Math.PI * 2.0);

        public static float[] Buffer(float seconds) => new float[(int)(seconds * Rate)];

        /// <summary>Deterministic white noise (xorshift32): every value equally likely, a flat spectrum. Same seed, same sound.</summary>
        public struct Noise
        {
            uint state;
            public Noise(uint seed) { state = seed == 0 ? 0x9E3779B9u : seed; }

            public float Next()
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                return state / (float)uint.MaxValue * 2f - 1f;
            }

            /// <summary>Uniform in [0, 1).</summary>
            public float Next01() => (Next() + 1f) * 0.5f;
        }

        /// <summary>
        /// Formula 3: the one-pole low-pass filter, y ← y + a·(x − y) with a = 1 − e^(−2π·fc/fs).
        /// It follows the input, but slowly, so fast wiggles (high frequencies) are smoothed away. High-pass = x − lowpass(x).
        /// </summary>
        public struct OnePole
        {
            float y, a;

            public OnePole(float cutoffHz) { y = 0f; a = Coefficient(cutoffHz); }

            public static float Coefficient(float cutoffHz) => 1f - (float)Math.Exp(-TwoPi * cutoffHz / Rate);
            public void SetCutoff(float cutoffHz) => a = Coefficient(cutoffHz);
            public float Low(float x) { y += a * (x - y); return y; }
            public float High(float x) { y += a * (x - y); return x - y; }
        }

        /// <summary>
        /// Formula 4: pink noise (−3 dB per octave, "rain on a roof") from white noise with Paul Kellet's economy filter:
        /// three leaky sums at different speeds. Equal energy per octave, which is how many natural sounds behave.
        /// </summary>
        public struct Pink
        {
            float b0, b1, b2;

            public float Next(ref Noise white)
            {
                float w = white.Next();
                b0 = 0.99765f * b0 + w * 0.0990460f;
                b1 = 0.96300f * b1 + w * 0.2965164f;
                b2 = 0.57000f * b2 + w * 1.0526913f;
                return (b0 + b1 + b2 + w * 0.1848f) * 0.25f;
            }
        }

        /// <summary>
        /// Formula 4b: brown noise (−6 dB per octave, "distant surf, rumble"): integrate white noise, with a slight leak
        /// so it doesn't drift away from zero (a random walk on a leash).
        /// </summary>
        public struct Brown
        {
            float y;

            public float Next(ref Noise white)
            {
                y = (y + 0.02f * white.Next()) * 0.998f;
                return y * 3.5f;
            }
        }

        /// <summary>
        /// Formula 2: a band-limited sawtooth by adding harmonics, Σ sin(2π·k·φ)/k for k = 1…N, stopping below Nyquist
        /// (otherwise high harmonics fold back as harsh "aliasing"). φ is the phase in cycles (0…1).
        /// </summary>
        public static float Saw(double phase, float fundamentalHz, int maxHarmonics)
        {
            int n = Math.Min(maxHarmonics, (int)(Rate * 0.45f / Math.Max(fundamentalHz, 1f)));
            double sum = 0.0;
            for (int k = 1; k <= n; k++) sum += Math.Sin(TwoPi * k * phase) / k;
            return (float)(sum * 0.6);
        }

        /// <summary>Formula 5: exponential decay with time constant τ: e^(−t/τ). Halves every τ·ln 2.</summary>
        public static float Decay(float t, float tau) => t < 0f ? 0f : (float)Math.Exp(-t / tau);

        /// <summary>Formula 5b: attack–sustain–release, smooth (smoothstep) at both ends. Returns 0…1.</summary>
        public static float Asr(float t, float attack, float length, float release)
        {
            if (t < 0f || t > length) return 0f;
            float a = attack > 0f ? Smooth(t / attack) : 1f;
            float r = release > 0f ? Smooth((length - t) / release) : 1f;
            return Math.Min(a, r);
        }

        static float Smooth(float x)
        {
            x = Math.Clamp(x, 0f, 1f);
            return x * x * (3f - 2f * x);
        }

        /// <summary>
        /// Formula 7: a bell. Struck metal rings at INHARMONIC partials (not 1, 2, 3… × f), each fading at its own speed;
        /// higher partials die first, so the tone mellows as it rings. Added into buffer at startSeconds.
        /// </summary>
        public static void Bell(float[] buffer, float startSeconds, float frequency, float gain, float length = 1.2f)
        {
            float[] ratios = { 1f, 2.76f, 5.40f, 8.93f };
            float[] amps = { 1f, 0.5f, 0.25f, 0.12f };
            float[] taus = { length * 0.45f, length * 0.22f, length * 0.11f, length * 0.06f };
            int start = (int)(startSeconds * Rate);
            int count = Math.Min(buffer.Length - start, (int)(length * Rate));
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                float attack = Math.Min(1f, t / 0.003f);           // 3 ms: no click at the start
                float s = 0f;
                for (int p = 0; p < ratios.Length; p++)
                    s += amps[p] * Decay(t, taus[p]) * (float)Math.Sin(TwoPi * frequency * ratios[p] * t);
                buffer[start + i] += gain * attack * s * 0.5f;
            }
        }

        /// <summary>
        /// Formula 6: make a seamless loop with an equal-power crossfade. The last F samples are faded OUT (cos) while the
        /// first F fade IN (sin) on top of them, then the tail is dropped. cos² + sin² = 1 keeps the loudness of uncorrelated
        /// noise constant through the seam (a plain linear fade would dip by 3 dB in the middle).
        /// </summary>
        public static float[] MakeLoop(float[] s, float fadeSeconds)
        {
            int f = Math.Min((int)(fadeSeconds * Rate), s.Length / 3);
            int n = s.Length - f;
            var result = new float[n];
            Array.Copy(s, result, n);
            for (int i = 0; i < f; i++)
            {
                double t = i / (double)f;
                float fadeIn = (float)Math.Sin(t * Math.PI * 0.5);
                float fadeOut = (float)Math.Cos(t * Math.PI * 0.5);
                result[i] = s[i] * fadeIn + s[n + i] * fadeOut;
            }
            return result;
        }

        /// <summary>Remove any DC offset (average), then scale so the loudest sample is exactly `peak`.</summary>
        public static void Normalize(float[] s, float peak)
        {
            double mean = 0.0;
            for (int i = 0; i < s.Length; i++) mean += s[i];
            mean /= Math.Max(1, s.Length);
            float max = 1e-6f;
            for (int i = 0; i < s.Length; i++)
            {
                s[i] -= (float)mean;
                max = Math.Max(max, Math.Abs(s[i]));
            }
            float k = peak / max;
            for (int i = 0; i < s.Length; i++) s[i] *= k;
        }

        /// <summary>Root-mean-square level: the "average loudness" of a buffer (used by tests and the docs).</summary>
        public static float Rms(float[] s)
        {
            double sum = 0.0;
            for (int i = 0; i < s.Length; i++) sum += s[i] * s[i];
            return (float)Math.Sqrt(sum / Math.Max(1, s.Length));
        }
    }
}
