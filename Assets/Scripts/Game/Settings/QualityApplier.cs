using Lighthouse.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Lighthouse.Game
{
    /// <summary>
    /// Turns the Graphics and Volume settings into actual changes (M8, docs/07 formula 6). Graphics: Low:
    /// - one global shader keyword, LIGHTHOUSE_LOW_QUALITY: the ocean skips its per-pixel wave normals and ripples,
    ///   the beam skips its noise (both shaders compile a cheap variant for it);
    /// - a runtime post-processing Volume (priority 100) that switches bloom and film grain off, layered on top of
    ///   the Day/Night profiles WITHOUT editing those assets;
    /// - rain capped at 500 particles instead of 1500.
    /// Volume: AudioListener.volume from the decibel slider (formula 5), ready for M9's sounds.
    /// </summary>
    public sealed class QualityApplier : MonoBehaviour
    {
        public const string LowQualityKeyword = "LIGHTHOUSE_LOW_QUALITY";

        [SerializeField] ParticleSystem rain;
        [SerializeField] int rainParticlesHigh = 1500;
        [SerializeField] int rainParticlesLow = 500;

        Volume lowVolume;
        VolumeProfile lowProfile;
        int highOceanCells = -1;

        void OnEnable()
        {
            GameSettingsService.Changed += Apply;
            Apply();
        }

        void OnDisable()
        {
            GameSettingsService.Changed -= Apply;
            Shader.DisableKeyword(LowQualityKeyword);   // don't leave the editor in Low after Play mode
        }

        void Update()
        {
            // The ocean may enable after us (scene load order): apply once it exists.
            if (highOceanCells < 0 && OceanSurface.Active != null) Apply();
        }

        void OnDestroy()
        {
            if (lowProfile != null) Destroy(lowProfile);
        }

        public void Apply()
        {
            GameSettings s = GameSettingsService.Current;
            bool low = s.Graphics == GraphicsQuality.Low;

            if (low) Shader.EnableKeyword(LowQualityKeyword);
            else Shader.DisableKeyword(LowQualityKeyword);

            EnsureLowVolume();
            lowVolume.weight = low ? 1f : 0f;

            if (rain != null)
            {
                ParticleSystem.MainModule main = rain.main;
                main.maxParticles = low ? rainParticlesLow : rainParticlesHigh;
            }

            AudioListener.volume = GameSettings.VolumeToGain(s.Volume01);

            // M11: a lighter ocean mesh on Low (60% of the cells per side = about 36% of the vertices).
            OceanSurface ocean = OceanSurface.Active;
            if (ocean != null)
            {
                if (highOceanCells < 0) highOceanCells = ocean.Cells;
                ocean.Cells = low ? Mathf.RoundToInt(highOceanCells * 0.6f) : highOceanCells;
            }
        }

        void EnsureLowVolume()
        {
            if (lowVolume != null) return;
            lowProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            lowProfile.name = "Low quality overrides (runtime)";
            Bloom bloom = lowProfile.Add<Bloom>(true);
            bloom.intensity.Override(0f);
            FilmGrain grain = lowProfile.Add<FilmGrain>(true);
            grain.intensity.Override(0f);

            lowVolume = gameObject.AddComponent<Volume>();
            lowVolume.isGlobal = true;
            lowVolume.priority = 100f;          // above the Day/Night volume (priority 0): its values win where it overrides
            lowVolume.sharedProfile = lowProfile;
        }
    }
}
