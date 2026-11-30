using System;
using Lighthouse.Core;
using UnityEngine;

namespace Lighthouse.Game
{
    /// <summary>
    /// M7 "The Storm": runs tonight's weather (Core.StormSettings) during Level 2.
    /// - Current: sets OceanSurface.Current every frame (gusty, formula 3). Ships drift, captains crab.
    /// - Rain: heavier each night and slanted by the wind.
    /// - Waves: rougher sea (OceanSurface.WaveScale).
    /// - Lightning (from night 4): a Poisson schedule of strikes; each one flashes the sky and moon, draws a bolt,
    ///   lets every captain see every rock for half a second, and its thunder arrives later (≈3 s per km),
    ///   shaking the camera and startling the crews.
    /// Uses scaled time, so the storm pauses while the Upgrade Shop is open.
    /// </summary>
    public sealed class StormDirector : MonoBehaviour
    {
        [SerializeField] NightWatchDirector director;
        [SerializeField] TimeOfDay timeOfDay;
        [SerializeField] ParticleSystem rain;
        [SerializeField] LightningBoltView bolt;
        [Tooltip("Horizontal rain speed per m/s of current (the wind drives the current, and slants the rain).")]
        [SerializeField] float rainWindFactor = 14f;
        [Tooltip("Rain falls slightly slanted even without a current (M1 default).")]
        [SerializeField] Vector3 rainBaseWind = new Vector3(-1.5f, 0f, 0f);
        [Header("Where bolts appear (units from the lighthouse)")]
        [SerializeField] float boltNear = 70f;
        [SerializeField] float boltFar = 115f;
        [SerializeField] float boltTop = 60f;

        static readonly int StormWindId = Shader.PropertyToID("_StormWind");
        static readonly int StormRainId = Shader.PropertyToID("_StormRain");

        StormSettings settings;
        LightningSchedule schedule;
        CameraSway sway;
        float clock;

        public StormSettings Settings => settings;
        /// <summary>Raised the moment lightning strikes (for UI or effects).</summary>
        public event Action<LightningStrike> Struck;
        /// <summary>Raised when the thunder of a strike arrives. M9 plays the sound here (louder when Closeness is high).</summary>
        public event Action<LightningStrike> Thundered;

        void OnEnable()
        {
            if (director == null) return;
            director.NightStarted += OnNightStarted;
            if (director.Storm != null) OnNightStarted();   // re-enabled mid-night
        }

        void OnDisable()
        {
            if (director != null)
            {
                director.NightStarted -= OnNightStarted;
                director.Lightning = false;
            }
            Calm();
        }

        void OnNightStarted()
        {
            settings = director.Storm;
            schedule = new LightningSchedule(settings, director.Settings.Seed);
            clock = 0f;
            if (OceanSurface.Active != null) OceanSurface.Active.WaveScale = settings.WaveScale;
            Shader.SetGlobalFloat(StormRainId, Mathf.Clamp01(settings.RainRate / 1500f));
            if (rain != null)
            {
                ParticleSystem.EmissionModule emission = rain.emission;
                emission.rateOverTime = settings.RainRate;
            }
            if (bolt != null) bolt.Hide();
        }

        void Update()
        {
            if (settings == null || director == null) return;
            clock += Time.deltaTime;

            // ---- current (and the wind that drives it) ---------------------------------------------------
            StormCurrent.At(settings, clock, out float cx, out float cz);
            var current = new Vector3(cx, 0f, cz);
            if (OceanSurface.Active != null) OceanSurface.Active.Current = current;
            Shader.SetGlobalVector(StormWindId, current * 4f);   // the beam's mist drifts with the wind
            SlantRain(current);

            // ---- lightning --------------------------------------------------------------------------------
            if (!director.NightRunning)
            {
                director.Lightning = false;
                if (timeOfDay != null) timeOfDay.SetFlash(0f);
                if (bolt != null) bolt.Hide();
                return;
            }

            LightningStrike strike = schedule.Tick(clock);
            if (strike != null)
            {
                ShowBolt(strike);
                Struck?.Invoke(strike);
            }

            float brightness = schedule.Brightness(clock);
            // M9 accessibility (reduce motion and flashing): one soft glow instead of 2–4 bright flickers.
            // Repeated full-screen flashes can trigger photosensitive seizures (WCAG 2.3.1: no more than 3 flashes per second).
            if (GameSettingsService.Current.ReduceMotion && schedule.Last != null)
                brightness = 0.3f * Synth.Decay(clock - schedule.Last.Time, 0.4f);
            director.Lightning = schedule.Revealing(clock);   // captains see every rock for 0.5 s (formula 5)
            if (timeOfDay != null) timeOfDay.SetFlash(brightness);
            if (bolt != null) bolt.SetBrightness(brightness);

            LightningStrike thunder;
            while ((thunder = schedule.PopThunder(clock)) != null) OnThunder(thunder);
        }

        void SlantRain(Vector3 current)
        {
            if (rain == null) return;
            Vector3 wind = rainBaseWind + current * rainWindFactor;
            ParticleSystem.VelocityOverLifetimeModule velocity = rain.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(wind.x);   // all three axes must use the same curve mode
            velocity.y = new ParticleSystem.MinMaxCurve(0f);
            velocity.z = new ParticleSystem.MinMaxCurve(wind.z);
        }

        void ShowBolt(LightningStrike s)
        {
            if (bolt == null) return;
            // Close strikes (loud, soon thunder) appear nearer; far ones further out in the haze.
            float distance = Mathf.Lerp(boltFar, boltNear, s.Closeness);
            ShipMath.PointOnBearing(0f, 0f, distance, s.Bearing, out float x, out float z);
            var rng = new System.Random(s.BoltSeed);
            float drift = (float)(rng.NextDouble() * 16.0 - 8.0);
            var top = new System.Numerics.Vector3(x + drift, boltTop, z + drift * 0.5f);
            var bottom = new System.Numerics.Vector3(x, -0.5f, z);
            bolt.Show(LightningBolt.Generate(s.BoltSeed, top, bottom));
        }

        void OnThunder(LightningStrike s)
        {
            if (sway == null && Camera.main != null) sway = Camera.main.GetComponent<CameraSway>();
            if (sway != null) sway.AddTrauma(LightningSchedule.ThunderTrauma(s));

            float startle = LightningSchedule.ThunderStartle(s);
            foreach (NightShip ship in director.Ships)
                if (ship != null && ship.State == NightShipState.Sailing && ship.Brain != null)
                    ship.Brain.Panic.Startle(startle);

            Thundered?.Invoke(s);
        }

        // ---- testing aids (right-click the component header in Play mode) ----------------------------------

        [ContextMenu("Test: lightning strike now")]
        void TestStrike()
        {
            if (schedule != null) schedule.StrikeNow(clock);
        }

        [ContextMenu("Test: start night 4 (first night with lightning)")]
        void TestNight4()
        {
            if (Application.isPlaying && director != null) director.StartNight(4);
        }

        [ContextMenu("Test: start night 8 (full storm)")]
        void TestNight8()
        {
            if (Application.isPlaying && director != null) director.StartNight(8);
        }

        /// <summary>Back to a calm sea: no current, normal waves, no flash. (Leaving Level 2, or disabling the storm.)</summary>
        void Calm()
        {
            if (OceanSurface.Active != null)
            {
                OceanSurface.Active.Current = Vector3.zero;
                OceanSurface.Active.WaveScale = 1f;
            }
            Shader.SetGlobalVector(StormWindId, Vector4.zero);
            Shader.SetGlobalFloat(StormRainId, 0f);
            if (timeOfDay != null) timeOfDay.SetFlash(0f);
            if (bolt != null) bolt.Hide();
            settings = null;
        }
    }
}
