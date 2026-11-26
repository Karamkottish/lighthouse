using UnityEngine;

namespace Lighthouse.Game
{
    /// <summary>
    /// Visual-only motion on the ship's "Visual" child. With an OceanSurface in the scene the hull rides the
    /// real waves: it samples the water at bow, stern, port and starboard and derives height, pitch and roll
    /// (formula 7 in docs/ocean-and-daylight.md). Without an ocean it falls back to a gentle sine swell.
    /// It also leans the ship out of turns. The physics body (ShipController) always stays flat.
    /// </summary>
    public sealed class ShipBob : MonoBehaviour
    {
        [SerializeField] ShipController ship;

        [Header("Floating on the ocean")]
        [Tooltip("How deep the hull sits in the water.")]
        [SerializeField] float draft = 0.15f;
        [Tooltip("Distance between the bow and stern sample points.")]
        [SerializeField] float sampleLength = 2.2f;
        [Tooltip("Distance between the port and starboard sample points.")]
        [SerializeField] float sampleBeam = 0.9f;
        [Tooltip("How quickly the hull follows the water, 1/s. Lower = heavier ship.")]
        [SerializeField] float followSharpness = 5f;

        [Header("Fallback swell (no OceanSurface in the scene)")]
        [SerializeField] float heaveAmplitude = 0.08f;
        [SerializeField] float frequency = 0.35f;
        [SerializeField] float rollAmplitude = 3f;
        [SerializeField] float pitchAmplitude = 1.5f;

        [Header("Turning")]
        [Tooltip("Lean in degrees per (deg/s × u/s). 0.048 → 5° at full turn (35°/s) and top speed (3 u/s).")]
        [SerializeField] float turnLean = 0.048f;
        [SerializeField] float maxLean = 8f;

        Vector3 basePosition;
        float phase;
        float height, pitch, roll, lean;
        bool initialised;

        /// <summary>Bigger ships sample the water over a longer, wider footprint (set by ShipDressing).</summary>
        public void SetHullSize(float length, float beam)
        {
            sampleLength = length * 0.8f;
            sampleBeam = beam * 0.9f;
        }

        /// <summary>How deep the visual sits in the water. 0 for models whose waterline is already at y = 0.</summary>
        public void SetDraft(float value) => draft = value;

        void Awake()
        {
            if (ship == null) ship = GetComponentInParent<ShipController>();
            basePosition = transform.localPosition;
            phase = Random.value * Mathf.PI * 2f;
        }

        void Update()
        {
            float targetHeight, targetPitch, targetRoll;
            OceanSurface ocean = OceanSurface.Active;
            Transform root = ship != null ? ship.transform : transform.parent;

            if (ocean != null && root != null)
            {
                // Sample the water under four points of the hull (formula 7).
                Vector3 fwd = root.forward;
                fwd.y = 0f;
                fwd.Normalize();
                var right = new Vector3(fwd.z, 0f, -fwd.x);
                Vector3 c = root.position;
                float hBow = ocean.HeightAt(c + fwd * (sampleLength * 0.5f));
                float hStern = ocean.HeightAt(c - fwd * (sampleLength * 0.5f));
                float hPort = ocean.HeightAt(c - right * (sampleBeam * 0.5f));
                float hStarboard = ocean.HeightAt(c + right * (sampleBeam * 0.5f));

                targetHeight = (hBow + hStern + hPort + hStarboard) * 0.25f - draft;
                // +X rotation = nose down, so a higher stern gives a positive pitch.
                targetPitch = Mathf.Atan2(hStern - hBow, sampleLength) * Mathf.Rad2Deg;
                // +Z rotation = starboard down, so a higher port side gives a positive roll.
                targetRoll = Mathf.Atan2(hPort - hStarboard, sampleBeam) * Mathf.Rad2Deg;
            }
            else
            {
                float w = 2f * Mathf.PI * frequency;
                float t = Time.time;
                targetHeight = heaveAmplitude * Mathf.Sin(w * t + phase);
                targetRoll = rollAmplitude * Mathf.Sin(0.8f * w * t + phase * 1.3f);
                targetPitch = pitchAmplitude * Mathf.Sin(1.1f * w * t + phase * 0.7f);
            }

            float targetLean = 0f;
            if (ship != null && ship.IsActive)
            {
                // Displacement hulls heel OUTWARD in a turn: turning to starboard (ω > 0) lowers the port side.
                targetLean = Mathf.Clamp(-turnLean * ship.TurnRateDeg * ship.ForwardSpeed, -maxLean, maxLean);
            }

            float k = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);   // frame-rate independent smoothing
            if (!initialised)
            {
                height = targetHeight; pitch = targetPitch; roll = targetRoll;
                initialised = true;
            }
            height = Mathf.Lerp(height, targetHeight, k);
            pitch = Mathf.Lerp(pitch, targetPitch, k);
            roll = Mathf.Lerp(roll, targetRoll, k);
            lean = Mathf.Lerp(lean, targetLean, 1f - Mathf.Exp(-3f * Time.deltaTime));

            transform.localPosition = basePosition + new Vector3(0f, height, 0f);
            transform.localRotation = Quaternion.Euler(pitch, 0f, roll + lean);
        }
    }
}
