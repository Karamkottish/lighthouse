using System;

namespace Lighthouse.Core
{
    public enum GraphicsQuality { Low = 0, High = 1 }

    /// <summary>
    /// The player's settings (M8, docs/07). Plain data plus load/save through IKeyValueStore (PlayerPrefs in the game,
    /// a dictionary in tests). The store only holds ints, so fractions are saved as whole percentages.
    /// </summary>
    public sealed class GameSettings
    {
        public const string GraphicsKey = "lh.settings.graphics";
        public const string VolumeKey = "lh.settings.volume";        // 0–100 (% of the slider, not of the gain!)
        public const string TurnKey = "lh.settings.turn";            // 50–200 (% of the default beam turn speed)
        public const string InvertScrollKey = "lh.settings.invertScroll";
        public const string TouchKey = "lh.settings.touch";          // 0 = auto, 1 = always, 2 = never

        public const float MinTurn = 0.5f, MaxTurn = 2f;
        /// <summary>The volume slider spans this many decibels (formula 5).</summary>
        public const float VolumeRangeDb = 40f;

        public GraphicsQuality Graphics = GraphicsQuality.High;
        /// <summary>Slider position 0 … 1 (NOT the gain: see VolumeToGain).</summary>
        public float Volume01 = 0.8f;
        /// <summary>Multiplier on the beam's turn speed and pointer smoothing.</summary>
        public float TurnSpeed = 1f;
        public bool InvertScroll;
        public TouchControlsMode TouchControls = TouchControlsMode.Auto;

        public enum TouchControlsMode { Auto = 0, Always = 1, Never = 2 }

        public static GameSettings Load(IKeyValueStore store, GraphicsQuality defaultGraphics)
        {
            return new GameSettings
            {
                Graphics = (GraphicsQuality)Math.Clamp(store.GetInt(GraphicsKey, (int)defaultGraphics), 0, 1),
                Volume01 = Math.Clamp(store.GetInt(VolumeKey, 80), 0, 100) / 100f,
                TurnSpeed = Math.Clamp(store.GetInt(TurnKey, 100) / 100f, MinTurn, MaxTurn),
                InvertScroll = store.GetInt(InvertScrollKey, 0) != 0,
                TouchControls = (TouchControlsMode)Math.Clamp(store.GetInt(TouchKey, 0), 0, 2),
            };
        }

        public void Save(IKeyValueStore store)
        {
            store.SetInt(GraphicsKey, (int)Graphics);
            store.SetInt(VolumeKey, (int)Math.Round(Volume01 * 100f));
            store.SetInt(TurnKey, (int)Math.Round(TurnSpeed * 100f));
            store.SetInt(InvertScrollKey, InvertScroll ? 1 : 0);
            store.SetInt(TouchKey, (int)TouchControls);
            store.Save();
        }

        /// <summary>
        /// Formula 5: a volume slider should be linear in DECIBELS, because loudness is perceived logarithmically
        /// (about −10 dB sounds half as loud). Slider s ∈ [0, 1] → dB = −40·(1 − s) → gain = 10^(dB/20). s = 0 is silence.
        /// </summary>
        public static float VolumeToGain(float slider01)
        {
            if (slider01 <= 0.001f) return 0f;
            return (float)Math.Pow(10.0, SliderToDb(slider01) / 20.0);
        }

        public static float SliderToDb(float slider01) => VolumeRangeDb * (Math.Clamp(slider01, 0f, 1f) - 1f);   // (s − 1)·40: never "−0"
    }
}
