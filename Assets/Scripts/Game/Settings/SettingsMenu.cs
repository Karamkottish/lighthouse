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
        Button menuButton, closeButton, gfxHigh, gfxLow, touchAuto, touchOn, touchOff, resetButton, replayButton;
        Button text100, text115, text130;
        Slider ambience;
        Toggle captions, reduceMotion;
        Label caption, perf;
        Toggle showFps, autoQuality, batterySaver, vibration;
        Button quitButton;
        float captionUntil;
        float avgFrame = 1f / 60f, worstFrame, perfLabelTimer;
        static SettingsMenu instance;
        Label rotateHint;
        float rotateHintUntil = -1f;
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
            replayButton = root.Q<Button>("replay-tutorials");
            rotateHint = root.Q<Label>("rotate-hint");
            volume = root.Q<Slider>("volume");
            turn = root.Q<Slider>("turn");
            invertScroll = root.Q<Toggle>("invert-scroll");
            gfxNote = root.Q<Label>("gfx-note");
            volumeNote = root.Q<Label>("volume-note");
            turnNote = root.Q<Label>("turn-note");
            ambience = root.Q<Slider>("ambience");
            captions = root.Q<Toggle>("captions");
            reduceMotion = root.Q<Toggle>("reduce-motion");
            text100 = root.Q<Button>("text-100");
            text115 = root.Q<Button>("text-115");
            text130 = root.Q<Button>("text-130");
            caption = root.Q<Label>("caption");
            perf = root.Q<Label>("perf");
            showFps = root.Q<Toggle>("show-fps");
            autoQuality = root.Q<Toggle>("auto-quality");
            batterySaver = root.Q<Toggle>("battery-saver");
            vibration = root.Q<Toggle>("vibration");
            quitButton = root.Q<Button>("quit-game");
            instance = this;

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
            if (replayButton != null) replayButton.clicked += OnReplayTutorials;
            // Phones held upright: the tip shows for 12 s (Responsive.uss decides WHEN it may show), or until tapped.
            rotateHint?.RegisterCallback<ClickEvent>(_ => HideRotateHint());
            volume.RegisterValueChangedCallback(e => Change(s => s.Volume01 = e.newValue));
            turn.RegisterValueChangedCallback(e => Change(s => s.TurnSpeed = e.newValue));
            invertScroll.RegisterValueChangedCallback(e => Change(s => s.InvertScroll = e.newValue));
            ambience?.RegisterValueChangedCallback(e => Change(s => s.Ambience01 = e.newValue));
            captions?.RegisterValueChangedCallback(e => Change(s => s.Captions = e.newValue));
            reduceMotion?.RegisterValueChangedCallback(e => Change(s => s.ReduceMotion = e.newValue));
            showFps?.RegisterValueChangedCallback(e => Change(s => s.ShowFps = e.newValue));
            autoQuality?.RegisterValueChangedCallback(e => Change(s => s.AutoQuality = e.newValue));
            batterySaver?.RegisterValueChangedCallback(e => Change(s => s.BatterySaver = e.newValue));
            vibration?.RegisterValueChangedCallback(e => Change(s => s.Vibration = e.newValue));
            if (quitButton != null)
            {
                quitButton.clicked += QuitGame;
                // M11: only where quitting makes sense. Browsers close the tab; Apple rejects apps with a quit button.
                bool canQuit = Application.platform == RuntimePlatform.Android ||
                               Application.platform == RuntimePlatform.WindowsPlayer ||
                               Application.platform == RuntimePlatform.OSXPlayer ||
                               Application.platform == RuntimePlatform.LinuxPlayer;
                quitButton.EnableInClassList("hidden", !canQuit);
            }
            // Vibration only matters on phones and tablets.
            vibration?.EnableInClassList("hidden", !Application.isMobilePlatform);
            if (text100 != null) text100.clicked += () => Change(s => s.TextScale = 1f);
            if (text115 != null) text115.clicked += () => Change(s => s.TextScale = 1.15f);
            if (text130 != null) text130.clicked += () => Change(s => s.TextScale = 1.3f);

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

            if (Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame)
                Change(s => s.ShowFps = !s.ShowFps);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // M11: store screenshots. F12 saves the game view (without the editor) at 1×, Shift+F12 at 2× resolution.
            if (Keyboard.current != null && Keyboard.current.f12Key.wasPressedThisFrame)
            {
                System.IO.Directory.CreateDirectory("Screenshots");
                int scale = Keyboard.current.shiftKey.isPressed ? 2 : 1;
                string file = $"Screenshots/Lighthouse-{System.DateTime.Now:yyyyMMdd-HHmmss}-{Screen.width * scale}x{Screen.height * scale}.png";
                ScreenCapture.CaptureScreenshot(file, scale);
                ShowCaption($"Screenshot saved: {file}");
            }
#endif
            UpdatePerf();

            if (captionUntil > 0f && Time.unscaledTime > captionUntil)
            {
                caption?.AddToClassList("hidden");
                captionUntil = 0f;
            }

            if (rotateHint != null && rotateHintUntil < 0f && rotateHint.resolvedStyle.display == DisplayStyle.Flex)
                rotateHintUntil = Time.unscaledTime + 12f;
            if (rotateHintUntil > 0f && Time.unscaledTime > rotateHintUntil) HideRotateHint();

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
            ambience?.SetValueWithoutNotify(s.Ambience01);
            captions?.SetValueWithoutNotify(s.Captions);
            reduceMotion?.SetValueWithoutNotify(s.ReduceMotion);
            showFps?.SetValueWithoutNotify(s.ShowFps);
            autoQuality?.SetValueWithoutNotify(s.AutoQuality);
            batterySaver?.SetValueWithoutNotify(s.BatterySaver);
            vibration?.SetValueWithoutNotify(s.Vibration);
            perf?.EnableInClassList("hidden", !s.ShowFps);
            text100?.EnableInClassList("seg--on", s.TextScale < 1.07f);
            text115?.EnableInClassList("seg--on", s.TextScale >= 1.07f && s.TextScale < 1.22f);
            text130?.EnableInClassList("seg--on", s.TextScale >= 1.22f);
        }

        /// <summary>
        /// M10 formula 5: frame time as an exponential moving average, avg ← avg + (dt − avg)·(1 − e^(−dt/0.5 s)), so the
        /// number is steady enough to read. "worst" is a decaying maximum: it jumps up on a hitch, then fades over ~1 s.
        /// Over 16.7 ms (under 60 FPS) the label turns red. The text updates 4× per second (no garbage every frame).
        /// </summary>
        void UpdatePerf()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;
            avgFrame += (dt - avgFrame) * (1f - Mathf.Exp(-dt / 0.5f));
            worstFrame = Mathf.Max(dt, worstFrame * Mathf.Exp(-dt / 1f));
            if (perf == null || !GameSettingsService.Current.ShowFps) return;
            perfLabelTimer -= dt;
            if (perfLabelTimer > 0f) return;
            perfLabelTimer = 0.25f;
            perf.text = $"{1f / avgFrame:0} FPS · {avgFrame * 1000f:0.0} ms · worst {worstFrame * 1000f:0} ms · res {PerformanceGovernor.RenderScale * 100f:0}% · {ResponsiveLayout.Current.ToString().ToLowerInvariant()} · {Screen.width}×{Screen.height}";
            perf.EnableInClassList("perf--slow", avgFrame > 1f / 59f);
        }

        /// <summary>M9 accessibility: show a sound caption for 3.5 s (called by AudioDirector when Captions is on).</summary>
        public static void ShowCaption(string text)
        {
            if (instance == null || instance.caption == null) return;
            instance.caption.text = text;
            instance.caption.RemoveFromClassList("hidden");
            instance.captionUntil = Time.unscaledTime + 3.5f;
        }

        void QuitGame()
        {
            PlayerPrefs.Save();
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        /// <summary>
        /// M11 (phones): when the app goes to the background (a call, the home button), save at once (the OS may close a
        /// background app without warning) and show the pause menu, so the player comes back to a paused game, not to a wreck.
        /// </summary>
        void OnApplicationPause(bool paused)
        {
            if (!paused) return;
            PlayerPrefs.Save();
            if (Application.isMobilePlatform && Application.platform != RuntimePlatform.WebGLPlayer && !IsOpen) Open();
        }

        void HideRotateHint()
        {
            if (rotateHint != null) rotateHint.style.display = DisplayStyle.None;   // inline style beats the stylesheet
            rotateHintUntil = float.MaxValue;
        }

        void OnReplayTutorials()
        {
            if (TutorialRunner.Instance != null) TutorialRunner.Instance.Replay();
            replayButton.text = "Tutorials will play again (now, or when you start a level)";
            Close();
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
