using UnityEngine;

namespace Lighthouse.Game
{
    /// <summary>
    /// A harbor entrance light: a real Point Light plus a glowing lamp mesh.
    /// Port and starboard differ in colour AND pattern (steady vs blinking), so colour-blind players
    /// can tell them apart (style guide, section 2).
    /// </summary>
    public sealed class HarborLight : MonoBehaviour
    {
        public enum Pattern { Steady, Blink }

        [SerializeField] Pattern pattern = Pattern.Steady;
        [SerializeField] float period = 1.6f;
        [Range(0.05f, 0.95f)] [SerializeField] float onFraction = 0.35f;
        [SerializeField] Light pointLight;
        [SerializeField] Renderer lampRenderer;
        [SerializeField] Color color = Color.red;
        [Tooltip("Emission multiplier (HDR). > 1 makes the lamp bloom.")]
        [SerializeField] float emission = 3f;
        [Tooltip("Brightness when 'off' in Blink mode: lamps dim rather than vanish.")]
        [Range(0f, 1f)] [SerializeField] float offLevel = 0.08f;

        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock block;
        float baseIntensity;
        float level = 1f;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            if (pointLight != null) baseIntensity = pointLight.intensity;
        }

        void Update()
        {
            bool on = pattern == Pattern.Steady || Mathf.Repeat(Time.time, period) < period * onFraction;
            // Quick fade instead of a hard cut: reads as a real lamp.
            level = Mathf.MoveTowards(level, on ? 1f : offLevel, Time.deltaTime * 8f);

            if (pointLight != null) pointLight.intensity = baseIntensity * level;
            if (lampRenderer != null)
            {
                // A property block changes this renderer only, without creating a material copy.
                lampRenderer.GetPropertyBlock(block);
                block.SetColor(EmissionColorId, color * (emission * level));
                lampRenderer.SetPropertyBlock(block);
            }
        }
    }
}
