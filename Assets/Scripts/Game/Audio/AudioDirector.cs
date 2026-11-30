using System.Collections;
using System.Collections.Generic;
using Lighthouse.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Lighthouse.Game
{
    /// <summary>
    /// All the game's sound (M9, docs/09). At start-up it synthesizes every clip from Core.SoundBank, one per frame, and
    /// turns each into an AudioClip (AudioClip.Create + SetData). Nothing is loaded from disk.
    /// - Ambience loops (2D): sea always; wind and rain follow the time of day and tonight's storm; a soft pad at night; gulls by day.
    /// - Event sounds: it LISTENS to events the game already raises (foghorn, thunder, wrecks, saved ships, Level 1 arrivals
    ///   and decisions, any UI button click), so no gameplay script needs to know audio exists.
    /// - World sounds (horns, wrecks, gulls) are 3D: louder and panned towards where they happen.
    /// - Captions (accessibility): important sounds can also be shown as text.
    /// Master volume = AudioListener.volume (QualityApplier). The Ambience setting scales the loops.
    /// </summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        [SerializeField] TimeOfDay timeOfDay;
        [SerializeField] StormDirector storm;
        [SerializeField] FoghornController foghorn;
        [SerializeField] NightWatchDirector night;
        [SerializeField] ClearanceDirector day;
        [Tooltip("Any UIDocument on the shared panel: every Button click anywhere plays the click sound.")]
        [SerializeField] UIDocument uiDocument;

        [Header("Mix (linear gains, before the player's settings)")]
        [SerializeField] float seaGain = 0.55f;
        [SerializeField] float rainGain = 0.5f;
        [SerializeField] float windGain = 0.45f;
        [SerializeField] float padGain = 0.2f;
        [Tooltip("Seconds for ambience to fade between day, night and storm levels.")]
        [SerializeField] float fadeSeconds = 1.5f;

        const int PoolSize = 10;

        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly List<AudioSource> pool = new List<AudioSource>();
        AudioSource sea, rain, wind, pad;
        int nextSource;
        float gullTimer = 6f;
        bool ready, clicksHooked, hooked;

        public static AudioDirector Instance { get; private set; }
        public bool Ready => ready;

        void Awake() => Instance = this;

        IEnumerator Start()
        {
            // Build one clip per frame: ~10 ms each instead of one 100–400 ms freeze (WebGL is single-threaded).
            foreach (System.Func<SynthClip> recipe in SoundBank.Recipes)
            {
                SynthClip c = recipe();
                AudioClip clip = AudioClip.Create(c.Name, c.Samples.Length, 1, c.SampleRate, false);
                clip.SetData(c.Samples, 0);
                clips[c.Name] = clip;
                yield return null;
            }

            for (int i = 0; i < PoolSize; i++) pool.Add(NewSource($"Voice {i}", null, false));
            sea = NewSource("Sea", clips[SoundBank.Sea], true);
            rain = NewSource("Rain", clips[SoundBank.Rain], true);
            wind = NewSource("Wind", clips[SoundBank.Wind], true);
            pad = NewSource("Night pad", clips[SoundBank.NightPad], true);
            foreach (AudioSource loop in new[] { sea, rain, wind, pad })
            {
                loop.volume = 0f;
                loop.time = Random.Range(0f, loop.clip.length * 0.9f);   // don't start every loop at the same spot
                loop.Play();
            }
            ready = true;
        }

        AudioSource NewSource(string sourceName, AudioClip clip, bool loop)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.clip = clip;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.dopplerLevel = 0f;
            src.rolloffMode = AudioRolloffMode.Linear;   // formula 9: predictable falloff across a 50 m bay
            src.minDistance = 15f;
            src.maxDistance = 140f;
            return src;
        }

        void OnEnable() => Hook();
        void OnDisable() => Unhook();
        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (AudioClip c in clips.Values) if (c != null) Destroy(c);   // runtime-created assets: free them
        }

        void Hook()
        {
            if (hooked) return;
            hooked = true;
            if (foghorn != null) foghorn.Sounded += OnFoghorn;
            if (storm != null) storm.Thundered += OnThunder;
            if (night != null)
            {
                night.ShipSaved += OnShipSaved;
                night.ShipWrecked += OnShipWrecked;
            }
            if (day != null)
            {
                day.ShipArrived += OnShipArrived;
                day.Decided += OnDecided;
            }
        }

        void Unhook()
        {
            if (!hooked) return;
            hooked = false;
            if (foghorn != null) foghorn.Sounded -= OnFoghorn;
            if (storm != null) storm.Thundered -= OnThunder;
            if (night != null)
            {
                night.ShipSaved -= OnShipSaved;
                night.ShipWrecked -= OnShipWrecked;
            }
            if (day != null)
            {
                day.ShipArrived -= OnShipArrived;
                day.Decided -= OnDecided;
            }
        }

        // ------------------------------------------------------------------ ambience

        void Update()
        {
            if (!ready) return;
            HookClicks();

            GameSettings settings = GameSettingsService.Current;
            float ambience = GameSettings.VolumeToGain(settings.Ambience01);    // the same decibel curve as the master slider
            bool nightMode = timeOfDay != null && timeOfDay.CurrentMode == TimeOfDay.Mode.Night;
            StormSettings weather = night != null && night.isActiveAndEnabled ? night.Storm : null;
            float current = OceanSurface.Active != null ? OceanSurface.Active.Current.magnitude : 0f;

            float rainTarget = nightMode ? (weather != null ? Mathf.Clamp01(weather.RainRate / 1500f) : 0.5f) : 0f;
            float windTarget = nightMode ? 0.35f + 0.65f * Mathf.Clamp01(current / 0.45f) : 0.25f;
            float padTarget = nightMode ? 1f : 0f;

            // Formula 8: an exponential approach, v ← v + (target − v)·(1 − e^(−dt/T)): smooth, frame-rate independent.
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeSeconds));
            Approach(sea, seaGain * ambience, k);
            Approach(rain, rainGain * rainTarget * ambience, k);
            Approach(wind, windGain * windTarget * ambience, k);
            Approach(pad, padGain * padTarget * ambience, k);

            // Gulls by day: one call somewhere over the bay every 7–16 s.
            if (!nightMode && Time.timeScale > 0f)
            {
                gullTimer -= Time.deltaTime;
                if (gullTimer <= 0f)
                {
                    gullTimer = Random.Range(7f, 16f);
                    var at = new Vector3(Random.Range(-30f, 30f), 6f, Random.Range(5f, 40f));
                    PlayAt(SoundBank.Gull, at, 0.45f, 0.75f, Random.Range(0.9f, 1.15f));
                }
            }
        }

        static void Approach(AudioSource src, float target, float k) => src.volume += (target - src.volume) * k;

        void HookClicks()
        {
            if (clicksHooked || uiDocument == null || uiDocument.rootVisualElement?.panel == null) return;
            clicksHooked = true;
            // One listener on the panel's root catches every click in every document (they share one panel). TrickleDown:
            // we hear it on the way down, before the button handles it.
            uiDocument.rootVisualElement.panel.visualTree.RegisterCallback<ClickEvent>(e =>
            {
                if (e.target is Button) Play2D(SoundBank.Click, 0.35f);
            }, TrickleDown.TrickleDown);
        }

        // ------------------------------------------------------------------ playing

        public void Play2D(string clipName, float volume, float pitch = 1f, float delay = 0f) =>
            PlayAt(clipName, Vector3.zero, volume, 0f, pitch, delay);

        /// <summary>Play a clip from the voice pool. spatial: 0 = flat stereo (UI), 1 = fully 3D at `position`.</summary>
        public void PlayAt(string clipName, Vector3 position, float volume, float spatial, float pitch = 1f, float delay = 0f)
        {
            if (!ready || !clips.TryGetValue(clipName, out AudioClip clip)) return;
            // Round-robin, but prefer a voice that's free (so a long thunder isn't cut off by a click).
            AudioSource src = null;
            for (int i = 0; i < pool.Count && src == null; i++)
            {
                AudioSource candidate = pool[(nextSource + i) % pool.Count];
                if (!candidate.isPlaying) src = candidate;
            }
            if (src == null) src = pool[nextSource];
            nextSource = (nextSource + 1) % pool.Count;

            src.transform.position = position;
            src.spatialBlend = spatial;
            src.pitch = pitch;
            src.volume = volume;
            src.clip = clip;
            if (delay > 0f) src.PlayDelayed(delay); else src.Play();
        }

        static void Caption(string text)
        {
            if (GameSettingsService.Current.Captions) SettingsMenu.ShowCaption(text);
        }

        // ------------------------------------------------------------------ game events → sound

        void OnFoghorn()
        {
            PlayAt(SoundBank.Foghorn, new Vector3(0f, 9f, 0f), 1f, 0.3f);
            Caption("[Foghorn: a long, low note]");
        }

        void OnThunder(LightningStrike s)
        {
            bool near = s.Closeness > 0.55f;
            // Formula 9: loudness and pitch vary with distance, so no two claps sound alike.
            Play2D(near ? SoundBank.ThunderNear : SoundBank.ThunderFar, 0.45f + 0.55f * s.Closeness, Random.Range(0.85f, 1.1f));
            Caption(near ? "[Thunder cracks nearby]" : "[Distant thunder rolls]");
        }

        void OnShipWrecked(NightShip ship)
        {
            PlayAt(SoundBank.Wreck, ship.transform.position, 1f, 0.6f, Random.Range(0.9f, 1.05f));
#if UNITY_ANDROID || UNITY_IOS
            // M11: feel it on a phone too (MENU: Vibration). Android adds the VIBRATE permission automatically.
            if (GameSettingsService.Current.Vibration) Handheld.Vibrate();
#endif
            Caption("[Crash! A ship hit the rocks]");
        }

        void OnShipSaved(NightShip ship, int reward)
        {
            Play2D(SoundBank.Saved, 0.8f);
            Play2D(SoundBank.Coin, 0.55f, 1f, 0.3f);
            Caption("[Bells: a ship is safe in harbor]");
        }

        void OnShipArrived(ShipIdentity ship)
        {
            PlayAt(SoundBank.ShipHorn, ship.transform.position, 0.8f, 0.7f, Random.Range(0.9f, 1.1f));
            Caption("[Ship's horn: a ship is waiting at a buoy]");
        }

        void OnDecided(ShipIdentity ship, DecisionResult result)
        {
            Play2D(result.Correct ? SoundBank.Approve : SoundBank.Deny, 0.7f);
            if (result.MoneyDelta > 0) Play2D(SoundBank.Coin, 0.5f, 1f, 0.2f);
            Caption(result.Correct ? "[Chime: the right call]" : "[Low tone: the wrong call]");
        }
    }
}
