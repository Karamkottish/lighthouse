using Lighthouse.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Lighthouse.Game
{
    /// <summary>
    /// M8 settings + pause menu (Settings.uxml). Opens from the MENU button, Esc or gamepad Start, on every screen
    /// (title, Level 1, Level 2). Pauses the game while open (Time.timeScale = 0, like the shop). Every change is saved
    /// at once through GameSettingsService, which tells QualityApplier and the HUDs (the Changed event).
    /// "Reset all progress" needs a second click within 4 seconds, because there's no undo.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class SettingsMenu : MonoBehaviour
    {
        VisualElement root, panel;
        Button menuButton, closeButton, gfxHigh, gfxLow, touchAuto, touchOn, touchOff, resetButton;
        Slider volume, turn;
        Toggle invertScroll;
        Label gfxNote, volumeNote, turnNote;
        InputAction pauseAction;
        float resetArmedUntil;
        float timeScaleBefore = 1f;

        public static bool IsOpen { get; private set; }

        void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            panel = root.Q("settings");
            menuButton = root.Q<Button>("menu-button");
            closeButton = root.Q<Button>("settings-close");
            gfxHigh = root.Q<Button>("gfx-high");
            gfxLow = root.Q<Button>("gfx-low");
            touchAuto = root.Q<Button>("touch-auto");
            touchOn = root.Q<Button>("touch-on");
            touchOff = root.Q<Button>("touch-off");
            resetButton = root.Q<Button>("reset-progress");
            volume = root.Q<Slider>("volume");
            turn = root.Q<Slider>("turn");
            invertScroll = root.Q<Toggle>("invert-scroll");
            gfxNote = root.Q<Label>("gfx-note");
            volumeNote = root.Q<Label>("volume-note");
            turnNote = root.Q<Label>("turn-note");

            // Buttons must not keep keyboard focus: Space would "click" the focused one (and Space is the foghorn).
            root.Query<Button>().ForEach(b => b.focusable = false);

            menuButton.clicked += Toggle;
            closeButton.clicked += Close;
            gfxHigh.clicked += () => Change(s => s.Graphics = GraphicsQuality.High);
            gfxLow.clicked += () => Change(s => s.Graphics = GraphicsQuality.Low);
            touchAuto.clicked += () => Change(s => s.TouchControls = GameSettings.TouchControlsMode.Auto);
            touchOn.clicked += () => Change(s => s.TouchControls = GameSettings.TouchControlsMode.Always);
            touchOff.clicked += () => Change(s => s.TouchControls = GameSettings.TouchControlsMode.Never);
            resetButton.clicked += OnReset;
            volume.RegisterValueChangedCallback(e => Change(s => s.Volume01 = e.newValue));
            turn.RegisterValueChangedCallback(e => Change(s => s.TurnSpeed = e.newValue));
            invertScroll.RegisterValueChangedCallback(e => Change(s => s.InvertScroll = e.newValue));

            pauseAction = new InputAction("Pause", InputActionType.Button);
            pauseAction.AddBinding("<Keyboard>/escape");
            pauseAction.AddBinding("<Gamepad>/start");
            pauseAction.Enable();

            Refresh();
        }

        void OnDisable()
        {
            pauseAction?.Dispose();
            pauseAction = null;
            if (IsOpen) Close();
        }

        void Update()
        {
            UiPointer.Register(root.panel);   // all our documents share this panel: the beam asks it "is the pointer on UI?"

            if (pauseAction != null && pauseAction.WasPressedThisFrame())
            {
                // Esc also closes the shop; if the shop was open (or just closed this frame), let it have the key.
                if (IsOpen) Close();
                else if (!UpgradeShopUI.AnyOpen && UpgradeShopUI.LastClosedFrame != Time.frameCount) Open();
            }

            if (resetArmedUntil > 0f && Time.unscaledTime > resetArmedUntil)
            {
                resetArmedUntil = 0f;
                resetButton.text = "Reset all progress";
            }
        }

        void Toggle()
        {
            if (IsOpen) Close(); else Open();
        }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            timeScaleBefore = Time.timeScale;
            Time.timeScale = 0f;
            panel.RemoveFromClassList("hidden");
            Refresh();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            Time.timeScale = timeScaleBefore;   // back to exactly what it was (0 if the shop is still open underneath)
            panel.AddToClassList("hidden");
        }

        void Change(System.Action<GameSettings> edit)
        {
            edit(GameSettingsService.Current);
            GameSettingsService.Save();
            Refresh();
        }

        /// <summary>Make every control show the current settings (without firing their change events again).</summary>
        void Refresh()
        {
            GameSettings s = GameSettingsService.Current;
            gfxHigh.EnableInClassList("seg--on", s.Graphics == GraphicsQuality.High);
            gfxLow.EnableInClassList("seg--on", s.Graphics == GraphicsQuality.Low);
            gfxNote.text = s.Graphics == GraphicsQuality.High
                ? "Full look: wave detail, beam mist and rain streaks, bloom, film grain, 1500 raindrops."
                : "Faster: simpler water and beam, no bloom or grain, 500 raindrops. For phones and older laptops.";

            touchAuto.EnableInClassList("seg--on", s.TouchControls == GameSettings.TouchControlsMode.Auto);
            touchOn.EnableInClassList("seg--on", s.TouchControls == GameSettings.TouchControlsMode.Always);
            touchOff.EnableInClassList("seg--on", s.TouchControls == GameSettings.TouchControlsMode.Never);

            volume.SetValueWithoutNotify(s.Volume01);
            float db = GameSettings.SliderToDb(s.Volume01);
            volumeNote.text = s.Volume01 <= 0.001f
                ? "Muted"
                : $"{Mathf.RoundToInt(s.Volume01 * 100f)}%  =  {db:0} dB  =  gain {GameSettings.VolumeToGain(s.Volume01):0.00}  (sounds arrive in M9)";

            turn.SetValueWithoutNotify(s.TurnSpeed);
            turnNote.text = $"Beam turn speed ×{s.TurnSpeed:0.00}";
            invertScroll.SetValueWithoutNotify(s.InvertScroll);
        }

        void OnReset()
        {
            if (resetArmedUntil <= 0f)
            {
                resetArmedUntil = Time.unscaledTime + 4f;
                resetButton.text = "Click again to erase money, upgrades and progress";
                return;
            }
            resetArmedUntil = 0f;
            Close();
            LevelManager.ResetAllProgress();
        }
    }
}
