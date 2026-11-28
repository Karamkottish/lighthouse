using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Lighthouse.Game
{
    /// <summary>
    /// Switches the whole look between Day (development / readability) and Night (the real game mood):
    /// sun or moon, ambient light, fog, sky, post-processing profile, rain, and the ocean's colours.
    /// One place owns all of it, so the rule "horizon colour = fog colour" can never drift apart.
    /// ExecuteAlways: change the mode in the Inspector and the scene updates in edit mode too.
    /// In Play mode, press T to toggle.
    /// </summary>
    [ExecuteAlways]
    public sealed class TimeOfDay : MonoBehaviour
    {
        public enum Mode { Day, Night }

        [Serializable]
        public sealed class Preset
        {
            [Header("Sun / moon")]
            public Color sunColor = Color.white;
            public float sunIntensity = 1f;
            public Vector3 sunEuler = new Vector3(35f, 150f, 0f);
            [Header("Sky (horizon = fog colour, always)")]
            public Color skyZenith = Color.blue;
            public Color skyHorizon = Color.white;
            [Header("Ambient light")]
            public AmbientMode ambientMode = AmbientMode.Trilight;
            public Color ambientSky = Color.grey;
            public Color ambientEquator = Color.grey;
            public Color ambientGround = Color.grey;
            [Header("Fog (exponential squared)")]
            public float fogDensity = 0.008f;
            [Header("Ocean colours")]
            public Color oceanDeep = Color.blue;
            public Color oceanScatter = Color.cyan;
            public Color oceanFoam = Color.white;
            public Color oceanAmbient = Color.grey;
            public float sunGlint = 3f;
            [Range(0f, 1f)] public float reflection = 0.9f;
            [Header("Other")]
            public VolumeProfile volumeProfile;
            public bool rain;
        }

        [SerializeField] Mode mode = Mode.Day;
        [SerializeField] bool toggleWithT = true;

        [Header("Scene references")]
        [SerializeField] Light sun;
        [SerializeField] Volume volume;
        [SerializeField] GameObject rain;
        [SerializeField] Material oceanMaterial;
        [SerializeField] Material skyMaterial;

        [Header("Presets (palette: docs/visual-style-guide.md)")]
        [SerializeField] Preset day = DefaultDay();
        [SerializeField] Preset night = DefaultNight();

        [Header("Lightning flash (M7, palette token lightning)")]
        [SerializeField] Color flashLight = new Color32(0xC9, 0xD6, 0xFF, 0xFF);
        [Tooltip("Extra moon intensity at the peak of a flash.")]
        [SerializeField] float flashIntensity = 2.4f;
        [SerializeField] Color flashZenith = new Color32(0x3A, 0x4A, 0x78, 0xFF);
        [SerializeField] Color flashHorizon = new Color32(0x8C, 0x9C, 0xC8, 0xFF);

        bool needsApply = true;
        float flash;

        public Mode CurrentMode => mode;

        public void SetMode(Mode newMode)
        {
            mode = newMode;
            Apply();
        }

        /// <summary>
        /// M7: a lightning flash, k = 0 (none) … 1 (peak). Brightens the moon and the sky, and keeps the
        /// "horizon = fog = background" rule while doing it. Cheap enough to call every frame
        /// (a few colour and float sets, no DynamicGI).
        /// </summary>
        public void SetFlash(float k)
        {
            k = Mathf.Clamp01(k);
            if (k == flash || (k > 0f && Mathf.Abs(k - flash) < 0.002f)) return;   // always land exactly on 0
            flash = k;
            Preset p = mode == Mode.Day ? day : night;

            if (sun != null)
            {
                sun.intensity = p.sunIntensity + flashIntensity * k;
                sun.color = Color.Lerp(p.sunColor, flashLight, k);
            }
            Color zenith = Color.Lerp(p.skyZenith, flashZenith, k);
            Color horizon = Color.Lerp(p.skyHorizon, flashHorizon, k * 0.8f);
            if (skyMaterial != null)
            {
                skyMaterial.SetColor("_Zenith", zenith);
                skyMaterial.SetColor("_Horizon", horizon);
            }
            RenderSettings.fogColor = horizon;
            Camera cam = Camera.main;
            if (cam != null) cam.backgroundColor = horizon;
            if (oceanMaterial != null)
            {
                oceanMaterial.SetColor("_SkyZenith", zenith);
                oceanMaterial.SetColor("_SkyHorizon", horizon);
            }
        }

        void OnEnable() => needsApply = true;
        void OnValidate() => needsApply = true;   // don't touch RenderSettings inside OnValidate; do it next Update

        void Update()
        {
            if (Application.isPlaying && toggleWithT && Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame)
            {
                mode = mode == Mode.Day ? Mode.Night : Mode.Day;
                needsApply = true;
            }
            if (needsApply) Apply();
        }

        public void Apply()
        {
            needsApply = false;
            flash = 0f;
            Preset p = mode == Mode.Day ? day : night;

            if (sun != null)
            {
                sun.type = LightType.Directional;
                sun.color = p.sunColor;
                sun.intensity = p.sunIntensity;
                sun.transform.rotation = Quaternion.Euler(p.sunEuler);
                RenderSettings.sun = sun;
            }

            if (skyMaterial != null)
            {
                skyMaterial.SetColor("_Zenith", p.skyZenith);
                skyMaterial.SetColor("_Horizon", p.skyHorizon);
                skyMaterial.SetColor("_SunColor", p.sunColor * (mode == Mode.Day ? 1f : 0.35f));
                RenderSettings.skybox = skyMaterial;
            }

            RenderSettings.ambientMode = p.ambientMode;
            RenderSettings.ambientSkyColor = p.ambientSky;
            RenderSettings.ambientEquatorColor = p.ambientEquator;
            RenderSettings.ambientGroundColor = p.ambientGround;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = p.skyHorizon;          // the seamless-horizon rule
            RenderSettings.fogDensity = p.fogDensity;

            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = skyMaterial != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                cam.backgroundColor = p.skyHorizon;
            }

            if (volume != null && p.volumeProfile != null) volume.sharedProfile = p.volumeProfile;
            if (rain != null) rain.SetActive(p.rain);

            if (oceanMaterial != null)
            {
                oceanMaterial.SetColor("_DeepColor", p.oceanDeep);
                oceanMaterial.SetColor("_ScatterColor", p.oceanScatter);
                oceanMaterial.SetColor("_FoamColor", p.oceanFoam);
                oceanMaterial.SetColor("_AmbientColor", p.oceanAmbient);
                oceanMaterial.SetColor("_SkyZenith", p.skyZenith);
                oceanMaterial.SetColor("_SkyHorizon", p.skyHorizon);
                oceanMaterial.SetFloat("_SunGlint", p.sunGlint);
                oceanMaterial.SetFloat("_ReflectionStrength", p.reflection);
            }

            DynamicGI.UpdateEnvironment(); // refresh ambient lighting for lit materials
        }

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;

        static Preset DefaultDay() => new Preset
        {
            sunColor = Hex("#FFF1D6"), sunIntensity = 1.4f, sunEuler = new Vector3(35f, 150f, 0f),
            skyZenith = Hex("#3D7CC9"), skyHorizon = Hex("#C9DCEB"),
            ambientMode = AmbientMode.Trilight,
            ambientSky = Hex("#9CC0E6"), ambientEquator = Hex("#B7C6D3"), ambientGround = Hex("#55606B"),
            fogDensity = 0.008f,
            oceanDeep = Hex("#0B3D5C"), oceanScatter = Hex("#1F8A9E"), oceanFoam = Hex("#F4FAFC"), oceanAmbient = Hex("#8EA9C4"),
            sunGlint = 3f, reflection = 0.9f,
            rain = false,
        };

        static Preset DefaultNight() => new Preset
        {
            sunColor = Hex("#7F96D6"), sunIntensity = 0.12f, sunEuler = new Vector3(55f, -35f, 0f),
            skyZenith = Hex("#070D1A"), skyHorizon = Hex("#0B1526"),
            ambientMode = AmbientMode.Flat,
            ambientSky = Hex("#0F1A2E"), ambientEquator = Hex("#0F1A2E"), ambientGround = Hex("#0F1A2E"),
            fogDensity = 0.018f,
            oceanDeep = Hex("#06121C"), oceanScatter = Hex("#0E3442"), oceanFoam = Hex("#9FB6C4"), oceanAmbient = Hex("#0F1A2E"),
            sunGlint = 1.5f, reflection = 0.6f,
            rain = true,
        };
    }
}
