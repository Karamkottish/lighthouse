using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Lighthouse.Game
{
    /// <summary>
    /// Media queries for UI Toolkit (docs/08). USS has no @media, so this component measures the screen and puts
    /// classes on every document root, exactly like a responsive framework puts "sm / md / lg / xl" on &lt;html&gt;:
    ///   bp-sm  (&lt; 640 logical px: phones in portrait)        bp-md (640–1023: phones in landscape, small tablets)
    ///   bp-lg  (1024–1599: tablets in landscape, laptops)     bp-xl (≥ 1600: desktops)
    ///   is-portrait / is-landscape, and is-short when the layout is under 720 units tall (phones in landscape).
    /// Responsive.uss then rearranges things with selectors like ".bp-sm .dossier { … }".
    ///
    /// It also sets the UI scale (formula 2: units per logical pixel per breakpoint, so text stays readable and buttons
    /// stay finger-sized), and pads every document by the device's safe area (iPhone notch / Dynamic Island, Android
    /// cut-outs and gesture bar).
    /// </summary>
    public sealed class ResponsiveLayout : MonoBehaviour
    {
        public enum Breakpoint { Sm, Md, Lg, Xl }

        [SerializeField] PanelSettings panelSettings;
        [Header("Layout units per logical pixel (bigger = smaller UI)")]
        [SerializeField] float smUnits = 1.15f;
        [SerializeField] float mdUnits = 1.25f;
        [SerializeField] float lgUnits = 1.2f;
        [Tooltip("At xl the layout is always this wide (the original 1920×1080 design).")]
        [SerializeField] float xlDesignWidth = 1920f;

        static readonly string[] BreakpointClasses = { "bp-sm", "bp-md", "bp-lg", "bp-xl" };

        public static Breakpoint Current { get; private set; } = Breakpoint.Xl;
        public static bool Portrait { get; private set; }
        public static event Action Changed;

        // Original PanelSettings values: the asset is shared, and in the editor runtime changes would be saved into it.
        PanelScaleMode originalMode;
        float originalScale;
        bool saved;

        UIDocument document;
        float recheckTimer;
        int lastWidth, lastHeight, lastChildCount = -1;
        Rect lastSafe;
        string lastClasses = "";

        void OnEnable()
        {
            document = GetComponent<UIDocument>();
            if (panelSettings == null && document != null) panelSettings = document.panelSettings;
            if (panelSettings == null) return;
            originalMode = panelSettings.scaleMode;
            originalScale = panelSettings.scale;
            saved = true;
            lastWidth = -1;
            GameSettingsService.Changed += ForceRefresh;   // M9: the Text size setting changes the scale
        }

        void ForceRefresh() => lastWidth = -1;

        void OnDisable()
        {
            GameSettingsService.Changed -= ForceRefresh;
            if (saved && panelSettings != null)
            {
                panelSettings.scaleMode = originalMode;
                panelSettings.scale = originalScale;
            }
        }

        void Update()
        {
            IPanel panel = document != null ? document.rootVisualElement?.panel : null;
            if (panel == null || panelSettings == null) return;
            int children = panel.visualTree.childCount;
            // Re-apply when the screen changes (rotation, resize), a document appears, or every second just in case
            // (a level's UI can switch off and another on in the same frame, leaving the count unchanged).
            recheckTimer -= Time.unscaledDeltaTime;
            bool same = Screen.width == lastWidth && Screen.height == lastHeight && Screen.safeArea == lastSafe && children == lastChildCount;
            if (same && recheckTimer > 0f) return;
            recheckTimer = 1f;
            lastWidth = Screen.width;
            lastHeight = Screen.height;
            lastSafe = Screen.safeArea;
            lastChildCount = children;
            Apply(panel);
        }

        void Apply(IPanel panel)
        {
            // ---- formula 1: device pixels → logical pixels → breakpoint ----
            float dpr = DevicePixelRatio();
            float logicalW = Screen.width / dpr, logicalH = Screen.height / dpr;
            Breakpoint bp = logicalW < 640f ? Breakpoint.Sm : logicalW < 1024f ? Breakpoint.Md : logicalW < 1600f ? Breakpoint.Lg : Breakpoint.Xl;

            // ---- formula 2: how many layout units one logical pixel gets ----
            float units = bp == Breakpoint.Sm ? smUnits : bp == Breakpoint.Md ? mdUnits : bp == Breakpoint.Lg ? lgUnits : xlDesignWidth / logicalW;
            units /= Mathf.Max(1f, GameSettingsService.Current.TextScale);   // M9 accessibility: 115% / 130% = fewer units per px = bigger UI
            float scale = dpr / units;                         // device pixels per layout unit
            panelSettings.scaleMode = PanelScaleMode.ConstantPixelSize;
            panelSettings.scale = scale;

            float layoutH = Screen.height / scale;
            bool portrait = logicalH > logicalW;
            bool isShort = layoutH < 720f;

            string classes = BreakpointClasses[(int)bp] + (portrait ? " is-portrait" : " is-landscape") + (isShort ? " is-short" : "");
            Current = bp;
            Portrait = portrait;

            // ---- formula 3: the safe area, in layout units ----
            Rect safe = Screen.safeArea;
            float left = safe.xMin / scale;
            float right = (Screen.width - safe.xMax) / scale;
            float top = (Screen.height - safe.yMax) / scale;    // Screen y goes UP, layout y goes DOWN
            float bottom = safe.yMin / scale;

            // Classes on the panel root AND on each document root (the element that holds the document's style sheets).
            SetClasses(panel.visualTree, bp, portrait, isShort);
            foreach (VisualElement doc in panel.visualTree.Children())
            {
                SetClasses(doc, bp, portrait, isShort);
                doc.style.position = Position.Absolute;
                doc.style.left = left;
                doc.style.right = right;
                doc.style.top = top;
                doc.style.bottom = bottom;
            }

            if (classes != lastClasses)
            {
                lastClasses = classes;
                Debug.Log($"[Lighthouse] Layout: {classes} · {logicalW:0}×{logicalH:0} logical px · scale {scale:0.00}");
                Changed?.Invoke();
            }
        }

        static void SetClasses(VisualElement e, Breakpoint bp, bool portrait, bool isShort)
        {
            for (int i = 0; i < BreakpointClasses.Length; i++) e.EnableInClassList(BreakpointClasses[i], i == (int)bp);
            // "is-" prefix: ".portrait" is already the captain's picture in Level 1.
            e.EnableInClassList("is-portrait", portrait);
            e.EnableInClassList("is-landscape", !portrait);
            e.EnableInClassList("is-short", isShort);
        }

        /// <summary>
        /// Formula 1: device pixels per logical ("CSS") pixel.
        /// Desktops report a reliable DPI (96 = 100% scaling). Phone browsers don't always (Unity's web template may render
        /// at 1× while the OS says 3×), so on mobile we estimate from the shape of the screen instead: a phone (long/short ≥ 1.7)
        /// is about 390 logical px across its short side, a tablet about 800.
        /// </summary>
        public static float DevicePixelRatio()
        {
            float shortSide = Mathf.Min(Screen.width, Screen.height);
            float longSide = Mathf.Max(Screen.width, Screen.height);
            if (Application.isMobilePlatform)
            {
                bool phone = longSide / Mathf.Max(1f, shortSide) >= 1.7f;
                return Mathf.Max(1f, shortSide / (phone ? 390f : 800f));
            }
            float dpi = Screen.dpi > 0f ? Screen.dpi : 96f;
            // Sanity clamp: no real screen is narrower than 320 logical px on its short side.
            return Mathf.Clamp(dpi / 96f, 1f, Mathf.Max(1f, shortSide / 320f));
        }
    }
}
