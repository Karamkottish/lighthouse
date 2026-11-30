using System.Collections.Generic;
using Lighthouse.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Lighthouse.Game
{
    /// <summary>
    /// The Level 1 interface (UI Toolkit): HUD, Harbor Bulletin, the ship dossier with the captain's portrait,
    /// floating "!" markers over waiting ships, decision feedback and the end-of-shift summary.
    /// Web analogy: Clearance.uxml = HTML, Clearance.uss = CSS, this class = the JavaScript.
    /// Click a ship (or its marker) to inspect it; Y approves, N denies, Esc closes.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class ClearanceUI : MonoBehaviour
    {
        [SerializeField] ClearanceDirector director;
        [SerializeField] Camera viewCamera;
        [Tooltip("Height above the ship's waterline where its marker floats (units).")]
        [SerializeField] float markerHeight = 3.2f;

        VisualElement root, markersLayer, dossier, summary, portrait, patienceFill, manifest, rulesList, cargoGuide;
        Label moneyLabel, shiftLabel, progressLabel, dateLabel, briefingLabel, guideTitle, toast, hint;
        Label typeBadge, typeLabel, shipName, shipFlag, captainName, captainMeta, licenseNumber, licenseExpiry;
        Label requestLabel, crewLabel, registryName, registryNumber, registryCapacity, summaryTitle, summaryBody, recordsLabel;
        Button approveButton, denyButton, closeButton, summaryButton;

        readonly Dictionary<ShipIdentity, Label> markers = new Dictionary<ShipIdentity, Label>();
        readonly List<ShipIdentity> scratch = new List<ShipIdentity>();
        ShipIdentity selected;
        Button bulletinButton;
        VisualElement bulletin;
        float toastUntil;
        int shownMoney;
        int lastMoney = int.MinValue;
        int lastProgress = -1;
        int lastShownMoney = int.MinValue;

        /// <summary>Raised when the player opens a ship's papers (the tutorial listens).</summary>
        public event System.Action<ShipIdentity> DossierOpened;
        public bool IsDossierOpen => selected != null;
        public ShipIdentity Selected => selected;

        void OnEnable()
        {
            if (viewCamera == null) viewCamera = Camera.main;
            root = GetComponent<UIDocument>().rootVisualElement;

            markersLayer = root.Q("markers");
            dossier = root.Q("dossier");
            summary = root.Q("summary");
            portrait = root.Q("portrait");
            patienceFill = root.Q("patience-fill");
            manifest = root.Q("manifest");
            rulesList = root.Q("rules-list");
            cargoGuide = root.Q("cargo-guide");

            moneyLabel = root.Q<Label>("money-label");
            shiftLabel = root.Q<Label>("shift-label");
            progressLabel = root.Q<Label>("progress-label");
            dateLabel = root.Q<Label>("date-label");
            briefingLabel = root.Q<Label>("briefing-label");
            guideTitle = root.Q<Label>("guide-title");
            toast = root.Q<Label>("toast");
            hint = root.Q<Label>("hint");
            typeBadge = root.Q<Label>("type-badge");
            typeLabel = root.Q<Label>("type-label");
            shipName = root.Q<Label>("ship-name");
            shipFlag = root.Q<Label>("ship-flag");
            captainName = root.Q<Label>("captain-name");
            captainMeta = root.Q<Label>("captain-meta");
            licenseNumber = root.Q<Label>("license-number");
            licenseExpiry = root.Q<Label>("license-expiry");
            recordsLabel = root.Q<Label>("records-label");
            requestLabel = root.Q<Label>("request-label");
            crewLabel = root.Q<Label>("crew-label");
            registryName = root.Q<Label>("registry-name");
            registryNumber = root.Q<Label>("registry-number");
            registryCapacity = root.Q<Label>("registry-capacity");
            summaryTitle = root.Q<Label>("summary-title");
            summaryBody = root.Q<Label>("summary-body");

            approveButton = root.Q<Button>("approve-button");
            denyButton = root.Q<Button>("deny-button");
            closeButton = root.Q<Button>("close-button");
            summaryButton = root.Q<Button>("summary-button");

            // Phones (sm / md): the bulletin is a drawer opened from the HUD (Responsive.uss hides it until then).
            bulletin = root.Q("bulletin");
            bulletinButton = root.Q<Button>("bulletin-button");
            if (bulletinButton != null) bulletinButton.clicked += ToggleBulletin;

            Button levels = root.Q<Button>("switch-button");
            if (levels != null) levels.clicked += LevelManager.ReturnToLevelSelect;

            approveButton.clicked += Approve;
            denyButton.clicked += Deny;
            closeButton.clicked += CloseDossier;
            summaryButton.clicked += OnSummaryButton;

            if (director != null)
            {
                director.ShiftStarted += OnShiftStarted;
                director.ShiftEnded += OnShiftEnded;
                director.Decided += OnDecided;
                if (director.Settings != null) OnShiftStarted();   // in case the shift began before we enabled
            }
        }

        void OnDisable()
        {
            if (approveButton != null) approveButton.clicked -= Approve;
            if (denyButton != null) denyButton.clicked -= Deny;
            if (closeButton != null) closeButton.clicked -= CloseDossier;
            if (summaryButton != null) summaryButton.clicked -= OnSummaryButton;
            if (bulletinButton != null) bulletinButton.clicked -= ToggleBulletin;
            if (director != null)
            {
                director.ShiftStarted -= OnShiftStarted;
                director.ShiftEnded -= OnShiftEnded;
                director.Decided -= OnDecided;
            }
        }

        // ------------------------------------------------------------------ per frame

        void Update()
        {
            if (director == null || director.Settings == null) return;
            HandleInput();
            UpdateMarkers();
            UpdateHud();
            UpdateDossierTimer();
            if (toastUntil > 0f && Time.unscaledTime > toastUntil)
            {
                UiAnim.Hide(toast);
                toastUntil = 0f;
            }
        }

        void HandleInput()
        {
            if (Time.timeScale == 0f) return;   // the upgrade shop is open (game paused)
            Keyboard kb = Keyboard.current;
            if (kb != null && selected != null)
            {
                if (kb.yKey.wasPressedThisFrame) Approve();
                else if (kb.nKey.wasPressedThisFrame) Deny();
                else if (kb.escapeKey.wasPressedThisFrame) CloseDossier();
            }

            Pointer pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame || viewCamera == null) return;
            Vector2 screen = pointer.position.ReadValue();
            if (IsOverUI(screen)) return;   // buttons and cards get the click, not the world behind them

            // Click on a ship in the 3D world: a physics raycast from the camera through the pixel.
            Ray ray = viewCamera.ScreenPointToRay(screen);
            if (Physics.Raycast(ray, out RaycastHit hit, 500f))
            {
                var ship = hit.collider.GetComponentInParent<ShipIdentity>();
                if (ship != null) TrySelect(ship);
            }
        }

        bool IsOverUI(Vector2 screen)
        {
            if (root?.panel == null) return false;
            // Screen space has its origin bottom-left; panels use top-left.
            Vector2 panelPos = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screen.x, Screen.height - screen.y));
            return root.panel.Pick(panelPos) != null;
        }

        void UpdateMarkers()
        {
            // Add markers for new ships; drop markers for ships that were destroyed or are leaving.
            foreach (ShipIdentity s in director.Ships)
            {
                if (s == null || markers.ContainsKey(s) || s.State == ClearanceState.Departing) continue;
                var marker = new Label("?");
                marker.AddToClassList("marker");
                ShipIdentity target = s;
                marker.RegisterCallback<ClickEvent>(_ => TrySelect(target));
                markersLayer.Add(marker);
                markers[s] = marker;
            }

            scratch.Clear();
            foreach (KeyValuePair<ShipIdentity, Label> pair in markers)
                if (pair.Key == null || pair.Key.State == ClearanceState.Departing) scratch.Add(pair.Key);
            foreach (ShipIdentity gone in scratch)
            {
                markers[gone].RemoveFromHierarchy();
                markers.Remove(gone);
            }

            foreach (KeyValuePair<ShipIdentity, Label> pair in markers)
            {
                ShipIdentity s = pair.Key;
                Label m = pair.Value;
                Vector3 world = s.transform.position + Vector3.up * markerHeight;
                bool inFront = viewCamera.WorldToViewportPoint(world).z > 0f;
                m.style.display = inFront ? DisplayStyle.Flex : DisplayStyle.None;
                if (!inFront) continue;

                // 3D → panel coordinates (formula 3 in the Level 1 doc).
                Vector2 p = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, world, viewCamera);
                m.style.left = p.x;
                m.style.top = p.y;

                bool waiting = s.State == ClearanceState.Waiting;
                m.text = waiting ? "!" : "?";
                m.EnableInClassList("marker--approaching", !waiting);
                m.EnableInClassList("marker--selected", s == selected);
                m.EnableInClassList("marker--impatient", waiting && s.WaitTime > director.Patience * 0.7f);
            }
        }

        void UpdateHud()
        {
            int money = director.Ledger.Money;
            if (money != lastMoney)
            {
                if (lastMoney != int.MinValue) UiAnim.Pop(moneyLabel);   // M9 juice
                lastMoney = money;
            }
            // Count the displayed money towards the real value: a small "ticking" animation.
            shownMoney = (int)Mathf.MoveTowards(shownMoney, money, Mathf.Max(4f, Mathf.Abs(money - shownMoney) * 6f * Time.unscaledDeltaTime));
            // M11: only rebuild strings when the numbers change (no garbage every frame).
            if (shownMoney != lastShownMoney)
            {
                lastShownMoney = shownMoney;
                moneyLabel.text = $"${shownMoney:N0}";
            }
            int progressKey = director.Processed * 1000 + director.Settings.ShipCount;
            if (progressKey != lastProgress)
            {
                lastProgress = progressKey;
                progressLabel.text = $"{director.Processed} / {director.Settings.ShipCount} ships";
            }
        }

        void UpdateDossierTimer()
        {
            if (selected == null)
            {
                if (!dossier.ClassListContains("hidden")) CloseDossier();
                return;
            }
            float left = 1f - selected.WaitTime / director.Patience;
            patienceFill.style.width = Length.Percent(Mathf.Clamp01(left) * 100f);
            patienceFill.EnableInClassList("patience-fill--low", left < 0.3f);
        }

        // ------------------------------------------------------------------ dossier

        void TrySelect(ShipIdentity ship)
        {
            if (ship == null) return;
            if (ship.State != ClearanceState.Waiting)
            {
                ShowToast($"{ship.Profile.ShipName} is still approaching. Wait until it stops at a buoy.", good: true, seconds: 2.5f);
                return;
            }
            selected = ship;
            Fill(ship);
            dossier.RemoveFromClassList("hidden");
            hint.AddToClassList("hidden");
            ShowBulletin(false);              // on a phone, the papers need the screen
            DossierOpened?.Invoke(ship);
        }

        void ToggleBulletin() => ShowBulletin(bulletin != null && !bulletin.ClassListContains("bulletin--open"));

        /// <summary>Open or close the bulletin drawer (phones). On large screens the bulletin is always visible.</summary>
        public void ShowBulletin(bool open)
        {
            bulletin?.EnableInClassList("bulletin--open", open);
            bulletinButton?.EnableInClassList("pill--active", open);
        }

        void Fill(ShipIdentity s)
        {
            ShipProfile p = s.Profile;
            ShipTypeInfo info = p.TypeInfo;
            CaptainInfo c = p.Captain;

            typeBadge.text = info.Purpose;
            typeLabel.text = info.DisplayName;
            shipName.text = p.ShipName;
            shipFlag.text = $"Flag: {p.Flag}";

            portrait.style.backgroundImage = new StyleBackground(s.Portrait);
            captainName.text = $"Capt. {c.FullName}";
            captainMeta.text = $"Age {c.Age} · {c.YearsAtSea} years at sea";
            licenseNumber.text = $"License no. {c.LicenseNumber}";
            licenseExpiry.text = $"License expires: {Regulations.FormatDate(c.LicenseExpiry)}";

            // Upgrade: the records terminal does the date arithmetic for you (but you still decide).
            bool records = director.Upgrades != null && director.Upgrades.HasRecordsTerminal;
            recordsLabel.EnableInClassList("hidden", !records);
            if (records)
            {
                int days = (c.LicenseExpiry.Date - director.Rules.Today.Date).Days;
                recordsLabel.text = days >= 0
                    ? $"Records terminal: valid for {days} more day{(days == 1 ? "" : "s")}"
                    : $"Records terminal: EXPIRED {-days} day{(days == -1 ? "" : "s")} ago";
                recordsLabel.EnableInClassList("records--bad", days < 0);
            }

            requestLabel.text = p.Request == ClearanceRequest.Dock
                ? $"DOCK at {World.HomePort} to unload"
                : $"TRANSIT through the bay, bound for {p.Destination}";

            crewLabel.text = info.Type == ShipType.PassengerFerry
                ? $"{p.CrewAboard} crew aboard (passengers are listed in the manifest)"
                : $"{p.CrewAboard} crew aboard";

            registryName.text = $"Registered name: {p.RegistryName}";
            registryNumber.text = $"Registry no. {p.RegistryNumber} · {info.DisplayName}";
            registryCapacity.text = $"Registered crew capacity: {p.RegisteredCrewCapacity}";

            manifest.Clear();
            foreach (ManifestLine line in p.Manifest)
            {
                var row = new VisualElement();
                row.AddToClassList("manifest-row");
                var item = new Label(line.Item.Name);
                item.AddToClassList("manifest-item");
                var qty = new Label($"{line.Quantity:N0} {line.Item.Unit}");
                qty.AddToClassList("manifest-qty");
                row.Add(item);
                row.Add(qty);
                manifest.Add(row);
            }
        }

        void Approve() => DecideSelected(true);
        void Deny() => DecideSelected(false);

        void DecideSelected(bool approve)
        {
            if (selected == null) return;
            director.Decide(selected, approve);   // result arrives through the Decided event
        }

        void CloseDossier()
        {
            selected = null;
            dossier.AddToClassList("hidden");
        }

        // ------------------------------------------------------------------ director events

        void OnShiftStarted()
        {
            ShiftSettings s = director.Settings;
            Regulations r = s.Regulations;
            shiftLabel.text = $"LEVEL 1 · SHIFT {s.Shift} OF {ShiftPlan.Level1Shifts}";
            dateLabel.text = $"Today: {Regulations.FormatDate(r.Today)}";
            briefingLabel.text = s.Briefing;

            rulesList.Clear();
            foreach (string rule in r.DescribeRules())
            {
                var l = new Label(rule);
                l.AddToClassList("rule");
                if (rule.StartsWith("NOTICE")) l.AddToClassList("rule--notice");
                rulesList.Add(l);
            }

            bool showGuide = r.CheckCargoMatchesType;
            guideTitle.EnableInClassList("hidden", !showGuide);
            cargoGuide.EnableInClassList("hidden", !showGuide);
            cargoGuide.Clear();
            for (int i = 0; i < ShipTypeInfo.Count; i++)
            {
                ShipTypeInfo info = ShipTypeInfo.Get((ShipType)i);
                var names = new List<string>();
                foreach (CargoCategory cat in info.AllowedCargo) names.Add(CargoCatalog.CategoryName(cat));
                var l = new Label($"{info.DisplayName}: {string.Join(", ", names)}");
                l.AddToClassList("guide-row");
                cargoGuide.Add(l);
            }

            summary.AddToClassList("hidden");
            hint.RemoveFromClassList("hidden");
            shownMoney = director.Ledger.Money;
            ShowToast($"Shift {s.Shift}: {s.Briefing}", good: true, seconds: 6f);
        }

        void OnDecided(ShipIdentity ship, DecisionResult result)
        {
            if (ship == selected) CloseDossier();
            string reasons = result.Violations.Count > 0 ? "\n" + string.Join("\n", result.Violations) : "";
            ShowToast($"{ship.Profile.ShipName}: {result.Headline}{reasons}", result.Correct, 5f);
        }

        void OnShiftEnded()
        {
            CloseDossier();
            ClearanceLedger l = director.Ledger;
            int earned = l.Money - director.ShiftStartMoney;
            bool last = director.Shift >= ShiftPlan.Level1Shifts;
            summaryTitle.text = last ? "LEVEL 1 COMPLETE" : $"SHIFT {director.Shift} COMPLETE";
            summaryBody.text =
                $"Correct decisions: {l.Correct}\nWrong decisions: {l.Wrong}\nCaptains who gave up waiting: {l.Missed}\n\n" +
                $"Earned this shift: {(earned >= 0 ? "+" : "-")}${Mathf.Abs(earned):N0}\nBalance: ${l.Money:N0}" +
                "\n\nSpend your earnings in the upgrade shop: cranes, buoys, a lounge, a coast guard cutter…";
            summaryButton.text = last ? "Play Level 1 again" : $"Start shift {director.Shift + 1}";
            summary.RemoveFromClassList("hidden");
        }

        void OnSummaryButton()
        {
            summary.AddToClassList("hidden");
            director.ContinueAfterShift();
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
