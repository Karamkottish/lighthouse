using UnityEngine;

namespace Lighthouse.Game
{
    /// <summary>
    /// Makes the fixed camera feel alive in the storm: a slow, smooth sway from Perlin noise
    /// (not random jitter), plus an optional "trauma" shake for thunder and wrecks (used from M3/M7).
    /// Runs in LateUpdate, after everything else has moved this frame.
    /// </summary>
    public sealed class CameraSway : MonoBehaviour
    {
        [Header("Idle sway")]
        [SerializeField] float positionAmplitude = 0.15f;   // units
        [SerializeField] float rotationAmplitude = 0.6f;    // degrees
        [SerializeField] float frequency = 0.12f;           // noise cycles per second (slow = calm)

        [Header("Shake (trauma)")]
        [SerializeField] float maxShakeAngle = 2.5f;
        [SerializeField] float traumaDecay = 1.2f;          // trauma lost per second

        Vector3 basePosition;
        Quaternion baseRotation;
        float trauma;
        float seed;

        void Awake()
        {
            basePosition = transform.localPosition;
            baseRotation = transform.localRotation;
            seed = Random.value * 100f;
        }

        /// <summary>Add 0..1 of shake. Shake strength is trauma², so small hits stay subtle.</summary>
        public void AddTrauma(float amount) => trauma = Mathf.Clamp01(trauma + amount);

        void LateUpdate()
        {
            float t = Time.time * frequency;
            // PerlinNoise returns 0..1; remap to -1..1. Different offsets give independent channels.
            float nx = Mathf.PerlinNoise(seed, t) * 2f - 1f;
            float ny = Mathf.PerlinNoise(seed + 10f, t) * 2f - 1f;
            float nr = Mathf.PerlinNoise(seed + 20f, t) * 2f - 1f;

            trauma = Mathf.Max(0f, trauma - traumaDecay * Time.deltaTime);
            // M9 accessibility: "Reduce motion" keeps a quarter of the idle sway and a fifth of the shake.
            bool calm = GameSettingsService.Current.ReduceMotion;
            float shake = trauma * trauma * (calm ? 0.2f : 1f);
            float sway = calm ? 0.25f : 1f;
            float fast = Time.time * 25f;
            float sx = (Mathf.PerlinNoise(seed + 30f, fast) * 2f - 1f) * shake * maxShakeAngle;
            float sy = (Mathf.PerlinNoise(seed + 40f, fast) * 2f - 1f) * shake * maxShakeAngle;

            transform.localPosition = basePosition + new Vector3(nx, ny * 0.5f, 0f) * (positionAmplitude * sway);
            transform.localRotation = baseRotation * Quaternion.Euler(
                ny * rotationAmplitude * sway * 0.5f + sx,
                nx * rotationAmplitude * sway * 0.5f + sy,
                nr * rotationAmplitude * sway);
        }
    }
}
