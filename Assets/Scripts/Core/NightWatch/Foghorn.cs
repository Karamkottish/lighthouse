using System;

namespace Lighthouse.Core
{
    /// <summary>
    /// The foghorn (M8, docs/07): one long blast from the lighthouse. Its sound travels outwards as a ring
    /// (formula 1: r = v·t), and every crew the ring passes is calmed, more when close (formula 2: soft inverse-square).
    /// Then it needs CooldownSeconds to build pressure again. Pure C#: the game and the simulation share it.
    /// </summary>
    public sealed class FoghornModel
    {
        /// <summary>Seconds before the horn can sound again.</summary>
        public float CooldownSeconds = 12f;
        /// <summary>How fast the ring spreads, units/s. Real sound is 343 m/s; slowed down so you can SEE it reach ships.</summary>
        public float RingSpeed = 15f;
        /// <summary>The ring fades out here (the whole bay is ~48 units).</summary>
        public float MaxRadius = 45f;
        /// <summary>Panic removed right next to the horn.</summary>
        public float CalmAtSource = 0.6f;
        /// <summary>Distance at which the calming effect has dropped to half.</summary>
        public float HalfDistance = 16f;

        float cooldownLeft;
        float previous, current;
        bool active;

        public bool Ready => cooldownLeft <= 0f;
        /// <summary>0 right after a blast … 1 when ready again (for the HUD button's fill bar).</summary>
        public float Charge01 => 1f - Math.Clamp(cooldownLeft / Math.Max(CooldownSeconds, 0.01f), 0f, 1f);
        public bool RingActive => active;
        public float Radius => current;
        /// <summary>0 at the start of the ring's life, 1 when it fades out.</summary>
        public float RingProgress => current / Math.Max(MaxRadius, 0.01f);

        /// <summary>Blow the horn. Returns false (and does nothing) while it's recharging.</summary>
        public bool Sound()
        {
            if (!Ready) return false;
            cooldownLeft = CooldownSeconds;
            active = true;
            previous = current = 0f;
            return true;
        }

        /// <summary>Advance by dt seconds. After Tick, Crossed(d) tells whether the ring passed distance d during this step.</summary>
        public void Tick(float dt)
        {
            cooldownLeft = Math.Max(0f, cooldownLeft - dt);
            if (!active) return;
            if (current >= MaxRadius)
            {
                active = false;
                previous = current = 0f;
                return;
            }
            previous = current;
            current = Math.Min(MaxRadius, current + RingSpeed * dt);
        }

        /// <summary>
        /// Formula 1: did the ring's front pass distance d during the last step? True exactly once per blast for any
        /// d in (0, MaxRadius], whatever the frame rate (the interval (previous, current] never skips or repeats a value).
        /// </summary>
        public bool Crossed(float d) => active && d > previous && d <= current;

        /// <summary>Formula 2: calm(d) = C₀ / (1 + (d / d½)²). Inverse-square far away, finite (C₀) up close.</summary>
        public float CalmAt(float d)
        {
            float x = d / Math.Max(HalfDistance, 0.01f);
            return CalmAtSource / (1f + x * x);
        }
    }
}
