using System.Collections.Generic;
using Lighthouse.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Lighthouse.Game
{
    /// <summary>
    /// Runs the two guided tutorials (docs/08): "Sunlight" for Level 1 and "Lamplight" for Level 2. Each runs
    /// automatically the first time you play that level, and again via MENU → Replay tutorials.
    ///
    /// How it works: Core.TutorialProgress holds the steps and decides when one is done; this class only REPORTS
    /// what the player did (opened papers, swung the beam 60°, lit a ship…), shows the coach card (Tutorial.uxml),
    /// and draws a pulsing ring around whatever the step talks about: a UI element (by name) or a ship in the world.
    /// While a tutorial runs the game goes easy: Level 1 captains don't lose patience; Level 2 holds the first ship
    /// back until you've practised aiming and focusing, and its crews panic at half speed.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class TutorialRunner : MonoBehaviour
    {
        const string DoneKeyPrefix = "lh.tutorial.level";

        [SerializeField] ClearanceDirector level1;
        [SerializeField] ClearanceUI level1Ui;
        [SerializeField] NightWatchDirector level2;
        [SerializeField] LighthouseBeam beam;
        [SerializeField] FoghornController foghorn;
        [SerializeField] Camera viewCamera;
        [Tooltip("Height above a ship where the ring is drawn (matches the ship markers).")]
        [SerializeField] float markerHeight = 3.1f;

        public static TutorialRunner Instance { get; private set; }

        VisualElement root, card, ring, progressTrack, progressFill;
        Label kicker, title, body, waiting;
        Button nextButton, skipButton;

        TutorialProgress progress;
        int activeLevel;                      // 0 = none, 1 or 2
        readonly bool[] startedThisSession = new bool[3];
        float lastYaw, lastSpread;
        bool hooked;

        public bool IsRunning => activeLevel != 0;

        public static bool IsDone(int level) => PlayerPrefs.GetInt(DoneKeyPrefix + level, 0) != 0;

        void Awake() => Instance = this;

        void OnEnable()
        {
            if (viewCamera == null) viewCamera = Camera.main;
            root = GetComponent<UIDocument>().rootVisualElement;
            card = root.Q("tutorial-card");
            ring = root.Q("tutorial-ring");
            progressTrack = root.Q("tutorial-progress");
            progressFill = root.Q("tutorial-progress-fill");
            kicker = root.Q<Label>("tutorial-kicker");
            title = root.Q<Label>("tutorial-title");
            body = root.Q<Label>("tutorial-body");
            waiting = root.Q<Label>("tutorial-waiting");
            nextButton = root.Q<Button>("tutorial-next");
            skipButton = root.Q<Button>("tutorial-skip");
            nextButton.focusable = false;
            skipButton.focusable = false;
            nextButton.clicked += OnNext;
            skipButton.clicked += Finish;
        }

        void OnDisable()
        {
            nextButton.clicked -= OnNext;
            skipButton.clicked -= Finish;
            Unhook();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>MENU → Replay tutorials: forget that they were done, and restart the one for the level being played.</summary>
        public void Replay()
        {
            PlayerPrefs.DeleteKey(DoneKeyPrefix + 1);
            PlayerPrefs.DeleteKey(DoneKeyPrefix + 2);
            PlayerPrefs.Save();
            startedThisSession[1] = startedThisSession[2] = false;
            if (activeLevel != 0) Stop();
        }

        // ------------------------------------------------------------------ per frame

        void Update()
        {
            if (activeLevel == 0)
            {
                TryStart();
                return;
            }

            float dt = Time.deltaTime;
            TutorialStep step = progress.Current;
            if (step == null) { Finish(); return; }

            if (activeLevel == 1) WatchLevel1(step);
            else WatchLevel2(step, dt);

            if (activeLevel != 0) UpdateRing(progress.Current);
        }

        void TryStart()
        {
            if (level1 != null && level1.isActiveAndEnabled && level1.Settings != null && !IsDone(1) && !startedThisSession[1])
                Begin(1);
            else if (level2 != null && level2.isActiveAndEnabled && level2.Settings != null && !IsDone(2) && !startedThisSession[2])
                Begin(2);
        }

        void Begin(int level)
        {
            activeLevel = level;
            startedThisSession[level] = true;
            progress = new TutorialProgress(level == 1 ? TutorialScripts.Level1() : TutorialScripts.Level2());
            progress.StepChanged += OnStepChanged;
            Hook();
            if (beam != null)
            {
                lastYaw = beam.Yaw;
                lastSpread = beam.Spread;
            }
            card.RemoveFromClassList("hidden");
            OnStepChanged();
        }

        void Hook()
        {
            if (hooked) return;
            hooked = true;
            if (level1Ui != null) level1Ui.DossierOpened += OnDossierOpened;
            if (level1 != null) level1.Decided += OnDecided;
            if (level2 != null) level2.RockNoticed += OnRockNoticed;
            if (foghorn != null) foghorn.Sounded += OnHorn;
        }

        void Unhook()
        {
            if (!hooked) return;
            hooked = false;
            if (level1Ui != null) level1Ui.DossierOpened -= OnDossierOpened;
            if (level1 != null) level1.Decided -= OnDecided;
            if (level2 != null) level2.RockNoticed -= OnRockNoticed;
            if (foghorn != null) foghorn.Sounded -= OnHorn;
        }

        void OnDossierOpened(ShipIdentity _) => progress?.Report(TutorialGoal.DossierOpened);
        void OnDecided(ShipIdentity _, DecisionResult __)
        {
            if (progress == null) return;
            if (progress.Current != null && progress.Current.Target == "dossier") progress.Next();   // decided while still reading: fine
            progress.Report(TutorialGoal.Decided);
        }
        void OnRockNoticed(int _) => progress?.Report(TutorialGoal.RockNoticed);
        void OnHorn() => progress?.Report(TutorialGoal.SoundHorn);
        void OnNext() => progress?.Next();

        void WatchLevel1(TutorialStep step)
        {
            level1.PatiencePaused = true;
            if (step.Goal == TutorialGoal.ShipWaiting)
                foreach (ShipIdentity s in level1.Ships)
                    if (s != null && s.State == ClearanceState.Waiting) { progress.Report(TutorialGoal.ShipWaiting); break; }
            // Opened the papers in the same frame the ship stopped? Count it.
            if (step.Goal == TutorialGoal.DossierOpened && level1Ui != null && level1Ui.IsDossierOpen) progress.Report(TutorialGoal.DossierOpened);
            // The papers step only makes sense with papers on screen; if they were closed, go back to "open them".
            if (step.Target == "dossier" && level1Ui != null && !level1Ui.IsDossierOpen) RewindTo(TutorialGoal.DossierOpened);
        }

        void WatchLevel2(TutorialStep step, float dt)
        {
            level2.Gentle = true;
            // Hold the first ship back until the player reaches "Light the ship".
            level2.HoldSpawns = step.Goal == TutorialGoal.AimBeam || step.Goal == TutorialGoal.FocusBeam ||
                                (step.Goal == TutorialGoal.Next && progress.Index == 0);

            if (beam != null)
            {
                float yaw = beam.Yaw, spread = beam.Spread;
                progress.ReportAmount(TutorialGoal.AimBeam, BeamMath.DeltaAngle(lastYaw, yaw));
                progress.ReportAmount(TutorialGoal.FocusBeam, spread - lastSpread);
                lastYaw = yaw;
                lastSpread = spread;
            }
            if (progress.Current != null && progress.Current.Goal == TutorialGoal.LightShip)
                foreach (NightShip s in level2.Ships)
                    if (s != null && s.State == NightShipState.Sailing && s.Brain != null && s.Brain.IsLit)
                    {
                        progress.ReportAmount(TutorialGoal.LightShip, dt);
                        break;
                    }
            RefreshWaiting();
        }

        /// <summary>Steps can't be rewound in Core (on purpose: no going back). Restart the script and fast-forward instead.</summary>
        void RewindTo(TutorialGoal goal)
        {
            List<TutorialStep> steps = activeLevel == 1 ? TutorialScripts.Level1() : TutorialScripts.Level2();
            int target = steps.FindIndex(s => s.Goal == goal);
            progress.StepChanged -= OnStepChanged;
            progress = new TutorialProgress(steps);
            while (progress.Index < target)
            {
                TutorialStep s = progress.Current;
                if (s.Goal == TutorialGoal.Next) progress.Next(); else progress.Report(s.Goal);
            }
            progress.StepChanged += OnStepChanged;
            OnStepChanged();
        }

        // ------------------------------------------------------------------ the card

        void OnStepChanged()
        {
            TutorialStep step = progress.Current;
            if (step == null)
            {
                Finish();
                return;
            }

            bool touch = GameSettingsService.TouchControlsVisible || Touchscreen.current != null;
            string label = activeLevel == 1 ? "SUNLIGHT TUTORIAL" : "LAMPLIGHT TUTORIAL";
            kicker.text = $"{label} · {progress.Index + 1} / {progress.Count}";
            title.text = step.Title;
            body.text = step.BodyFor(touch);

            bool last = progress.Index == progress.Count - 1;
            bool isNext = step.Goal == TutorialGoal.Next;
            nextButton.EnableInClassList("hidden", !isNext);
            nextButton.text = last ? "Let's go!" : "Next";
            waiting.EnableInClassList("hidden", isNext);
            waiting.text = touch ? "Do it to continue" : "Do it to continue (or skip)";
            skipButton.EnableInClassList("hidden", last);

            bool measured = step.Goal == TutorialGoal.AimBeam || step.Goal == TutorialGoal.FocusBeam || step.Goal == TutorialGoal.LightShip;
            progressTrack.EnableInClassList("hidden", !measured);
            RefreshWaiting();

            // Phones: open the bulletin drawer while it's being explained, close it afterwards.
            if (activeLevel == 1 && level1Ui != null) level1Ui.ShowBulletin(step.Target == "bulletin");

            card.RemoveFromClassList("tutorial-card--pop");
            card.schedule.Execute(() => card.AddToClassList("tutorial-card--pop")).StartingIn(10);   // re-trigger the pop transition
        }

        void RefreshWaiting()
        {
            if (progress?.Current == null) return;
            progressFill.style.width = Length.Percent(progress.GoalProgress * 100f);
        }

        void UpdateRing(TutorialStep step)
        {
            if (step == null || string.IsNullOrEmpty(step.Target) || root.panel == null)
            {
                ring.AddToClassList("hidden");
                return;
            }

            Rect origin = root.worldBound;    // this document may be offset (safe area), so work relative to it
            float pulse = GameSettingsService.Current.ReduceMotion ? 1f : 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 6f);
            ring.style.scale = new Scale(new Vector3(pulse, pulse, 1f));

            if (step.Target == "ship")
            {
                Transform ship = FindShip(step.Goal);
                if (ship == null || viewCamera == null || viewCamera.WorldToViewportPoint(ship.position).z <= 0f)
                {
                    ring.AddToClassList("hidden");
                    return;
                }
                Vector2 p = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, ship.position + Vector3.up * markerHeight, viewCamera);
                const float size = 76f;
                PlaceRing(p.x - origin.x - size * 0.5f, p.y - origin.y - size * 0.75f, size, size, size * 0.5f);
                return;
            }

            VisualElement target = root.panel.visualTree.Q(step.Target);
            if (target == null || target.resolvedStyle.display == DisplayStyle.None || target.worldBound.width < 1f || !IsShown(target))
            {
                ring.AddToClassList("hidden");
                return;
            }
            Rect b = target.worldBound;
            const float pad = 8f;
            PlaceRing(b.x - origin.x - pad, b.y - origin.y - pad, b.width + pad * 2f, b.height + pad * 2f, 14f);
        }

        void PlaceRing(float x, float y, float w, float h, float radius)
        {
            ring.RemoveFromClassList("hidden");
            ring.style.left = x;
            ring.style.top = y;
            ring.style.width = w;
            ring.style.height = h;
            ring.style.borderTopLeftRadius = ring.style.borderTopRightRadius =
                ring.style.borderBottomLeftRadius = ring.style.borderBottomRightRadius = radius;
        }

        /// <summary>An element can be "display: flex" itself but sit inside a hidden parent: check the whole chain.</summary>
        static bool IsShown(VisualElement e)
        {
            for (VisualElement v = e; v != null; v = v.parent)
                if (v.resolvedStyle.display == DisplayStyle.None || v.ClassListContains("hidden")) return false;
            return true;
        }

        Transform FindShip(TutorialGoal goal)
        {
            if (activeLevel == 1 && level1 != null)
            {
                ShipIdentity best = null;
                foreach (ShipIdentity s in level1.Ships)
                {
                    if (s == null || s.State == ClearanceState.Departing) continue;
                    if (s.State == ClearanceState.Waiting) return s.transform;   // a waiting ship is always the one to click
                    if (best == null && goal == TutorialGoal.ShipWaiting) best = s;
                }
                return best != null ? best.transform : null;
            }
            if (activeLevel == 2 && level2 != null)
                foreach (NightShip s in level2.Ships)
                    if (s != null && s.State == NightShipState.Sailing) return s.transform;
            return null;
        }

        // ------------------------------------------------------------------ end

        void Finish()
        {
            if (activeLevel != 0)
            {
                PlayerPrefs.SetInt(DoneKeyPrefix + activeLevel, 1);
                PlayerPrefs.Save();
            }
            Stop();
        }

        void Stop()
        {
            if (level1 != null) level1.PatiencePaused = false;
            if (level2 != null)
            {
                level2.HoldSpawns = false;
                level2.Gentle = false;
            }
            if (activeLevel == 1 && level1Ui != null) level1Ui.ShowBulletin(false);
            if (progress != null) progress.StepChanged -= OnStepChanged;
            progress = null;
            activeLevel = 0;
            Unhook();
            card.AddToClassList("hidden");
            ring.AddToClassList("hidden");
        }
    }
}
