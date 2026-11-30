using System.Collections.Generic;
using Lighthouse.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Lighthouse.Game
{
    /// <summary>
    /// Level 2 interface: HUD (night, hull tokens, ships saved, money), a panic marker above every ship
    /// (cyan = calm → orange-red = panic, white ring = in your light, "!!" = frozen), toasts and the night summary.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class NightWatchUI : MonoBehaviour
    {
        [SerializeField] NightWatchDirector director;
        [SerializeField] Camera viewCamera;
        [Tooltip("M8: the foghorn (HORN button + recharge bar).")]
        [SerializeField] FoghornController foghorn;
        [Tooltip("M8: the beam, for the touch focus slider.")]
        [SerializeField] LighthouseBeam beam;
        [SerializeField] float markerHeight = 3f;
        [SerializeField] Color calm = new Color(0.5f, 0.89f, 1f);
        [SerializeField] Color panic = new Color(1f, 0.35f, 0.21f);

        VisualElement root, markersLayer, summary;
        Label nightLabel, hullLabel, savedLabel, stormLabel, moneyLabel, toast, hint, summaryTitle, summaryBody;
        Button summaryButton, switchButton, summarySwitchButton;
        readonly Dictionary<NightShip, Label> markers = new Dictionary<NightShip, Label>();
        readonly Dictionary<NightShip, float> calmedUntil = new Dictionary<NightShip, float>();
        VisualElement touch, hornFill;
        Button hornButton;
        Slider focusSlider;
        bool draggingFocus;
        int lastSaved = -1, lastHulls = -1, lastMoney = -1, lastNight = -1, lastShipCount = -1;
        readonly List<NightShip> scratch = new List<NightShip>();
        float toastUntil;

        void OnEnable()
        {
            if (viewCamera == null) viewCamera = Camera.main;
            root = GetComponent<UIDocument>().rootVisualElement;
            markersLayer = root.Q("markers");
            summary = root.Q("summary");
            nightLabel = root.Q<Label>("night-label");
            hullLabel = root.Q<Label>("hull-label");
            savedLabel = root.Q<Label>("saved-label");
            stormLabel = root.Q<Label>("storm-label");
            moneyLabel = root.Q<Label>("money-label");
            toast = root.Q<Label>("toast");
            hint = root.Q<Label>("hint");
            summaryTitle = root.Q<Label>("summary-title");
            summaryBody = root.Q<Label>("summary-body");
            summaryButton = root.Q<Button>("summary-button");
            switchButton = root.Q<Button>("switch-button");
            summarySwitchButton = root.Q<Button>("summary-switch-button");

            // M8 tools.
            touch = root.Q("touch");
            focusSlider = root.Q<Slider>("focus-slider");
            hornButton = root.Q<Button>("horn-button");
            hornFill = root.Q("horn-fill");
            if (hornButton != null) hornButton.clicked += OnHorn;
            if (focusSlider != null)
            {
                focusSlider.RegisterValueChangedCallback(OnFocusSlider);
                // While the finger is on the slider it drives the beam; otherwise the slider follows the beam (keys, wheel).
                focusSlider.RegisterCallback<PointerDownEvent>(_ => draggingFocus = true, TrickleDown.TrickleDown);
                focusSlider.RegisterCallback<PointerUpEvent>(_ => draggingFocus = false, TrickleDown.TrickleDown);
                focusSlider.RegisterCallback<PointerCaptureOutEvent>(_ => draggingFocus = false);
            }
            if (foghorn != null) foghorn.ShipCalmed += OnShipCalmed;
            GameSettingsService.Changed += ApplyTouchVisibility;
            ApplyTouchVisibility();
            // Buttons must not keep keyboard focus, or Space (the foghorn) would also "click" the last one used.
            root.Query<Button>().ForEach(b => b.focusable = false);

            summaryButton.clicked += OnContinue;
            switchButton.clicked += LevelManager.ReturnToLevelSelect;
            summarySwitchButton.clicked += LevelManager.ReturnToLevelSelect;
            if (director != null)
            {
                director.NightStarted += OnNightStarted;
                director.NightEnded += OnNightEnded;
                director.ShipSaved += OnShipSaved;
                director.ShipWrecked += OnShipWrecked;
                if (director.Settings != null) OnNightStarted();
            }
        }

        void OnDisable()
        {
            if (summaryButton != null) summaryButton.clicked -= OnContinue;
            if (hornButton != null) hornButton.clicked -= OnHorn;
            if (foghorn != null) foghorn.ShipCalmed -= OnShipCalmed;
            GameSettingsService.Changed -= ApplyTouchVisibility;
            if (switchButton != null) switchButton.clicked -= LevelManager.ReturnToLevelSelect;
            if (summarySwitchButton != null) summarySwitchButton.clicked -= LevelManager.ReturnToLevelSelect;
            if (director != null)
            {
                director.NightStarted -= OnNightStarted;
                director.NightEnded -= OnNightEnded;
                director.ShipSaved -= OnShipSaved;
                director.ShipWrecked -= OnShipWrecked;
            }
        }

        void Update()
        {
            if (director == null || director.Settings == null) return;
            // M11: only build new strings when a number actually changes (no garbage every frame: smoother on phones).
            if (director.Night != lastNight)
            {
                lastNight = director.Night;
                nightLabel.text = $"LEVEL 2 · NIGHT {director.Night}";
            }
            if (director.HullTokens != lastHulls)
            {
                if (lastHulls >= 0) UiAnim.Pop(hullLabel);   // M9 juice
                lastHulls = director.HullTokens;
                hullLabel.text = $"Hulls {director.HullTokens} / {director.Settings.HullTokens}";
                hullLabel.EnableInClassList("pill--hull-low", director.HullTokens <= 1);
            }
            if (director.Score.Saved != lastSaved || director.Settings.ShipCount != lastShipCount)
            {
                if (lastSaved >= 0 && director.Score.Saved != lastSaved) UiAnim.Pop(savedLabel);
                lastSaved = director.Score.Saved;
                lastShipCount = director.Settings.ShipCount;
                savedLabel.text = $"Saved {director.Score.Saved} / {director.Settings.ShipCount}";
            }
            if (director.Money != lastMoney)
            {
                if (lastMoney >= 0) UiAnim.Pop(moneyLabel);
                lastMoney = director.Money;
                moneyLabel.text = $"${director.Money:N0}";
            }
            if (stormLabel != null) stormLabel.EnableInClassList("pill--storm-flash", director.Lightning);
            UpdateTools();
            UpdateMarkers();
            if (toastUntil > 0f && Time.unscaledTime > toastUntil)
            {
                UiAnim.Hide(toast);
                toastUntil = 0f;
            }
        }

        void UpdateMarkers()
        {
            foreach (NightShip s in director.Ships)
            {
                if (s == null || markers.ContainsKey(s) || s.State != NightShipState.Sailing) continue;
                var m = new Label();
                m.AddToClassList("panic-marker");
                m.pickingMode = PickingMode.Ignore;
                markersLayer.Add(m);
                markers[s] = m;
            }

            scratch.Clear();
            foreach (KeyValuePair<NightShip, Label> pair in markers)
                if (pair.Key == null || pair.Key.State != NightShipState.Sailing) scratch.Add(pair.Key);
            foreach (NightShip gone in scratch)
            {
                markers[gone].RemoveFromHierarchy();
                markers.Remove(gone);
                calmedUntil.Remove(gone);
            }

            foreach (KeyValuePair<NightShip, Label> pair in markers)
            {
                NightShip s = pair.Key;
                Label m = pair.Value;
                Vector3 world = s.transform.position + Vector3.up * markerHeight;
                bool inFront = viewCamera.WorldToViewportPoint(world).z > 0f;
                m.style.display = inFront ? DisplayStyle.Flex : DisplayStyle.None;
                if (!inFront) continue;
                Vector2 p = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, world, viewCamera);
                m.style.left = p.x;
                m.style.top = p.y;

                float fear = s.Brain.Panic.Value;
                // Pulse faster as panic grows (and not by colour alone, for colour-blind players).
                float pulse = GameSettingsService.Current.ReduceMotion ? 1f : 1f + 0.18f * fear * Mathf.Sin(Time.time * (3f + 9f * fear));
                m.style.scale = new Scale(new Vector3(pulse, pulse, 1f));
                m.style.backgroundColor = Color.Lerp(calm, panic, fear);
                m.text = s.Brain.Panic.Frozen ? "!!" : "";
                m.EnableInClassList("panic-marker--lit", s.Brain.IsLit);
                m.EnableInClassList("panic-marker--frozen", s.Brain.Panic.Frozen);
                m.EnableInClassList("panic-marker--calmed", calmedUntil.TryGetValue(s, out float until) && Time.time < until);
            }
        }

        // ---- M8 keeper's tools -------------------------------------------------------------------------

        void UpdateTools()
        {
            if (foghorn != null && hornButton != null)
            {
                bool ready = foghorn.Ready;
                hornButton.EnableInClassList("horn-button--ready", ready);
                hornButton.EnableInClassList("horn-button--charging", !ready);
                hornFill.style.width = Length.Percent(foghorn.Charge01 * 100f);
            }
            if (beam != null && focusSlider != null && !draggingFocus && touch != null && !touch.ClassListContains("hidden"))
                focusSlider.SetValueWithoutNotify(beam.Focus01);
        }

        void OnHorn()
        {
            if (foghorn != null) foghorn.Sound();
        }

        void OnFocusSlider(ChangeEvent<float> e)
        {
            if (beam != null) beam.SetFocus01(e.newValue);
        }

        void OnShipCalmed(NightShip ship, float amount) => calmedUntil[ship] = Time.time + 0.6f;

        void ApplyTouchVisibility()
        {
            if (touch != null) touch.EnableInClassList("hidden", !GameSettingsService.TouchControlsVisible);
        }

        void OnNightStarted()
        {
            summary.AddToClassList("hidden");
            hint.RemoveFromClassList("hidden");
            NightSettings n = director.Settings;
            if (stormLabel != null && director.Storm != null) stormLabel.text = director.Storm.Describe();   // once per night, no per-frame strings
            ShowToast($"Night {n.Night}: {n.ShipCount} ships expected, {n.RockCount} rocks in the bay. Keep them in the light." + StormNote(), true, 7f);
        }

        /// <summary>M7: one sentence about tonight's weather, so the player knows what changed.</summary>
        string StormNote()
        {
            StormSettings w = director.Storm;
            if (w == null) return "";
            string note = "";
            if (w.CurrentSpeed > 0.01f)
                note += $" A current pushes ships {StormSettings.Compass(w.CurrentBearing)}: captains lean into it, but a frozen crew drifts.";
            if (w.HasLightning)
                note += " Lightning tonight: each flash shows captains every rock for a moment, but thunder scares the crews.";
            return note;
        }

        void OnShipSaved(NightShip ship, int reward)
        {
            string calmNote = ship.Brain.Panic.Average < NightScore.CalmThreshold ? " (calm crew bonus)" : "";
            string close = ship.MinClearance < NightScore.CloseCallDistance ? " (close call!)" : "";
            ShowToast($"{ship.name} is safe in harbor. +${reward}{calmNote}{close}", true, 4f);
        }

        void OnShipWrecked(NightShip ship)
        {
            ShowToast($"{ship.name} struck the rocks! One hull lost.", false, 4.5f);
        }

        void OnNightEnded(bool won)
        {
            NightScore s = director.Score;
            summaryTitle.text = won ? $"NIGHT {director.Night - 1} SURVIVED" : $"NIGHT {director.Night} LOST";
            summaryBody.text =
                $"Ships saved: {s.Saved}\nShips wrecked: {s.Wrecked}\nEarned: ${s.Earned:N0}" +
                (director.LastPerfectBonus > 0 ? $"\nPerfect night bonus: +${director.LastPerfectBonus:N0}" : "") +
                $"\nSavings: ${director.Money:N0}" +
                (won ? "\n\nThe next night brings more ships, more rocks and thicker fog." : "\n\nAll hulls lost. Try the same night again: same rocks, now you know where they are.");
            summaryButton.text = won ? $"Start night {director.Night}" : $"Retry night {director.Night}";
            summary.RemoveFromClassList("hidden");
        }

        void OnContinue()
        {
            summary.AddToClassList("hidden");
            director.ContinueAfterNight();
        }

        void ShowToast(string text, bool good, float seconds)
        {
            toast.text = text;
            toast.EnableInClassList("toast--good", good);
            toast.EnableInClassList("toast--bad", !good);
            UiAnim.ShowSliding(toast);
            toastUntil = Time.unscaledTime + seconds;
        }
    }
}
