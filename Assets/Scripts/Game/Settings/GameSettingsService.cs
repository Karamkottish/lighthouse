using System;
using Lighthouse.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Lighthouse.Game
{
    /// <summary>
    /// One shared copy of the player's settings (M8), loaded from PlayerPrefs the first time anyone asks.
    /// Like a tiny global store in a web app: read Current anywhere, call Save() after changing it, and listen to
    /// Changed to react (QualityApplier, the HUD's touch controls…).
    /// </summary>
    public static class GameSettingsService
    {
        static GameSettings current;

        public static GameSettings Current => current ??= GameSettings.Load(new PlayerPrefsStore(), DefaultGraphics);

        /// <summary>
        /// The first-launch Graphics setting (M11). Desktops start on High. Phones and tablets start on Low, except a native
        /// app on a clearly high-end device (≥ 6 GB RAM, ≥ 8 cores). Browsers on phones always start Low: they share the
        /// phone with the browser itself. Either way PerformanceGovernor adapts at runtime if the guess was wrong.
        /// </summary>
        public static GraphicsQuality DefaultGraphics
        {
            get
            {
                if (!Application.isMobilePlatform) return GraphicsQuality.High;
                bool highEnd = Application.platform != RuntimePlatform.WebGLPlayer &&
                               SystemInfo.systemMemorySize >= 6000 && SystemInfo.processorCount >= 8;
                return highEnd ? GraphicsQuality.High : GraphicsQuality.Low;
            }
        }

        public static event Action Changed;

        public static void Save()
        {
            Current.Save(new PlayerPrefsStore());
            Changed?.Invoke();
        }

        /// <summary>Show the on-screen focus slider? Auto = only when the device has a touch screen.</summary>
        public static bool TouchControlsVisible
        {
            get
            {
                switch (Current.TouchControls)
                {
                    case GameSettings.TouchControlsMode.Always: return true;
                    case GameSettings.TouchControlsMode.Never: return false;
                    default: return Touchscreen.current != null || Application.isMobilePlatform;
                }
            }
        }
    }

    /// <summary>
    /// "Is the pointer over a button, slider or panel right now?" All our UIDocuments share one PanelSettings asset,
    /// so they draw into ONE panel, and a single panel.Pick answers for every screen (HUDs, shop, settings).
    /// </summary>
    public static class UiPointer
    {
        static IPanel panel;

        public static void Register(IPanel p)
        {
            if (p != null) panel = p;
        }

        /// <summary>screen: pixels, origin bottom-left (Input System convention).</summary>
        public static bool IsOver(Vector2 screen)
        {
            if (panel == null) return false;
            // Panels measure from the TOP-left, and may be scaled (Scale With Screen Size): convert first.
            Vector2 panelPos = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, Screen.height - screen.y));
            return panel.Pick(panelPos) != null;
        }
    }
}
