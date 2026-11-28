# Tutorials + phone layout (sm · md · lg · xl)

**The idea:** a first-time player should never feel lost, on any screen.
- **Two guided tutorials** that run the first time you play each level:
  - **Sunlight tutorial** (Level 1, Harbor Clearance): 7 steps, from reading the bulletin to your first decision.
  - **Lamplight tutorial** (Level 2, Night Watch): 8 steps: swing, focus, light a ship, show it the rocks, read the crew, foghorn.

  Steps wait for you to **do** the thing; there's no "Next, Next, Next". A pulsing brass ring shows where to look. While a tutorial
  runs the game goes easy: Level 1 captains don't lose patience, and Level 2 holds the first ship back until you've practised, then
  its crews panic at half speed. **Skip** any time; replay from **MENU → Replay the tutorials**.
- **Phone-perfect layout** for Android and iPhone, in four breakpoints (like Tailwind/Bootstrap):

| Breakpoint | Logical width | Typical device | What changes |
|---|---|---|---|
| **sm** | < 640 px | phones held upright (iPhone 15: 390, Pixel: 412) | HUD wraps into 2 rows; **bulletin** and **ship papers** become **bottom sheets**; BULLETIN button; level cards stack; 44 px+ touch targets; bay FOV widened; "turn your phone" tip |
| **md** | 640–1023 | phones sideways (845 × 390), small tablets | bulletin drawer and papers on the right; tutorial card on the left; compact titles for the short height |
| **lg** | 1024–1599 | tablets sideways, laptops | bulletin and papers slightly narrower so the tutorial card fits between them |
| **xl** | ≥ 1600 | desktops | the original 1920 × 1080 design, unchanged |

Plus **safe areas** (iPhone notch / Dynamic Island / home bar, Android cut-outs and gesture bar) on every screen.

**New concepts:** logical vs device pixels (devicePixelRatio), media queries without @media (classes from code), UI scale per
breakpoint, safe areas, vertical vs horizontal field of view, accumulating input with angle wrap-around, and tutorial state machines
driven by game events.

---

## 1. Do it

1. Copy (as always):
   ```powershell
   powershell -ExecutionPolicy Bypass -File "C:\Users\karam\OneDrive\Desktop\web-game\tools\copy-to-unity.ps1" -UnityProject "C:\Dev\Lighthouse\My project (1)"
   ```
2. Wait for the compile (no red errors), then **Lighthouse → Tutorials + phone layout (sm · md · lg · xl)**. It re-runs M8 (and
   everything before it), then adds **Tutorial** (coach card, sorting order 15), **ResponsiveLayout** on *Settings*, and
   **CameraFit** on the main camera.
3. Play → **Start the day**: the Sunlight tutorial starts. Play → **Light the lamp**: the Lamplight tutorial starts.
4. **Test phone sizes in the editor:**
   - *Game view* → the resolution dropdown → **+** → add **390 × 844** (phone upright), **844 × 390** (sideways), **1366 × 768**, **1920 × 1080**.
     Switch while playing; the Console logs the layout, e.g. `Layout: bp-sm is-portrait · 390×844 logical px · scale 0.87`.
   - Or **Window → General → Device Simulator**: pick an iPhone or Android model. It also simulates the **notch / safe area** and
     sets `Application.isMobilePlatform`, so you see exactly what a phone sees.
5. On a real phone: the web build goes online in **M10** (itch.io / GitHub Pages), and you open the link on your phone.

### Files

```text
Core/Tutorial/Tutorial.cs                 TutorialGoal, TutorialStep, TutorialScripts (both scripts), TutorialProgress
Game/Tutorial/TutorialRunner.cs           runs them: events in, coach card + highlight ring out
Game/Settings/ResponsiveLayout.cs         breakpoints, UI scale, safe area (classes on every document root)
Game/Camera/CameraFit.cs                  keeps the bay's width in view on narrow screens
Game/Clearance/ClearanceDirector.cs, ClearanceUI.cs     PatiencePaused; DossierOpened event; bulletin drawer
Game/NightWatch/NightWatchDirector.cs     HoldSpawns, Gentle, RockNoticed event
Game/Settings/SettingsMenu.cs             Replay the tutorials; "turn your phone" tip
UI/Responsive.uss (new, included by every UXML)   UI/Tutorial.uxml/.uss (new)
UI/Clearance.uxml (BULLETIN button, scrollable bulletin), NightWatch.uxml, LevelSelect.uxml, Settings.uxml
Editor/TutorialAndPhoneSetupMenu.cs
```

---

## 2. The maths, with numbers

### Formula 1: device pixels vs logical pixels

**Math.** Screens report **device pixels**; layouts should think in **logical pixels** (CSS px, iOS points, Android dp):

```text
logical = device / dpr          (dpr = device pixels per logical pixel: 1 on a basic monitor, 3 on an iPhone)
```

Desktops report a trustworthy DPI, so dpr = DPI / 96. Phone browsers don't always (Unity's web template may draw the canvas at 1×
while the OS says 3×), so on mobile we use the screen's **shape** instead: a phone (long / short ≥ 1.7) is about **390 logical px**
across its short side, a tablet about **800**. Then **dpr = short side / 390** (or / 800).

**Worked example.** iPhone 15, native: 1179 × 2556 device px, ratio 2.17 → phone → dpr = 1179 / 390 = **3.02** → **390 × 845** logical → **sm**.
The same phone in a browser at 1×: 393 × 852 → dpr ≈ 1.0 → **390 × 845** again. Same layout either way ✓. iPad sideways 2360 × 1640
(ratio 1.44 → tablet): dpr = 1640 / 800 = 2.05 → 1151 × 800 → **lg**.

### Formula 2: how big the UI is (units per logical pixel)

**Math.** We pick how many **layout units** one logical pixel gets at each breakpoint, then tell the panel how many device pixels a unit is:

```text
units = 1.15 (sm) · 1.25 (md) · 1.2 (lg) · 1920 / logicalWidth (xl)
scale = dpr / units        (device px per layout unit: PanelSettings, Constant Pixel Size)
text on screen = fontSize / units   (in logical px)
```

**Worked example.** sm, iPhone: units 1.15 → the layout is 390 × 1.15 = **449 units** wide. A 19-unit label shows at 19 / 1.15 =
**16.5 logical px** (comfortable, like 16 px body text on the web). A 52-unit button is **45 px** tall: just above the 44 px finger-target
guideline. Desktop 1920 × 1080: units = 1 → exactly the original design.

| Device | Logical size | Breakpoint | Layout (units) | 19-unit text |
|---|---|---|---|---|
| iPhone 15 (upright) | 390 × 845 | sm | 449 × 972 | 16.5 px |
| iPhone 15 (sideways) | 845 × 390 | md (+ short) | 1057 × 488 | 15.2 px |
| Android 1080 × 2400 | 390 × 867 | sm | 449 × 997 | 16.5 px |
| iPad upright / sideways | 800 × 1151 / 1151 × 800 | md / lg | 1000 × 1439 / 1381 × 960 | 15.2 / 15.8 px |
| Laptop 1366 × 768 | 1366 × 768 | lg | 1639 × 922 | 15.8 px |
| Desktop 1920 × 1080 | 1920 × 1080 | xl | 1920 × 1080 | 19 px |

### Formula 3: safe areas (notches and home bars)

**Math.** `Screen.safeArea` is the rectangle that's guaranteed visible, in device pixels, with **y going up**. Layout y goes **down**, so:

```text
left = xMin / scale     right = (W − xMax) / scale     top = (H − yMax) / scale     bottom = yMin / scale
```

**Worked example.** iPhone 15 upright (1179 × 2556, scale = 3.02 / 1.15 = 2.63): safe area y from 102 to 2379 (59 pt and 34 pt insets × 3) → top inset
(2556 − 2379) / 2.63 = **67 units** (the Dynamic Island), bottom 102 / 2.63 = **39 units** (the home bar). Every document is inset by that,
so no button hides under the notch.

### Formula 4: keep the bay in view (vertical vs horizontal FOV)

**Math.** Unity's Field of View is **vertical**. The horizontal view depends on the aspect ratio A = width / height:

```text
tan(h/2) = A · tan(v/2)
```

The bay was framed at A₀ = 16 / 9 with v₀ = 50°, so h₀ = 2·atan(1.778 · tan 25°) = **79.3°**. On a narrower screen we keep that horizontal
view by solving for v (capped at 85° to avoid a fish-eye):

```text
v = 2·atan( tan(v₀/2) · A₀ / A )      if A < A₀,   else v₀
```

**Worked example.** iPad sideways, A = 1.44: v = 2·atan(0.466 · 1.778 / 1.44) = **59.9°**: the whole bay fits. A phone held upright (A = 0.46)
would need 122°, so it's capped at **85°**. That's why the "turn your phone sideways" tip appears there. Phones held sideways (A = 2.17)
keep 50° and see a little *more* to the sides.

### Formula 5: "swing the beam 60°" (accumulating with wrap-around)

**Math.** Each frame the runner adds |Δyaw| where Δ is the **shortest signed angle** (M1's `DeltaAngle`), so crossing north doesn't count as a
huge swing: 359° → 1° is **+2°**, not −358°. The step is done when the total reaches 60°. Focus works the same way (20° of spread) and
"light the ship" sums the seconds the ship is lit (1.5 s).

**Worked example.** Five frames of 13° each: 65° ≥ 60° → done on the fifth frame. Focusing 12° narrower and then 9° wider counts as **21°**
(we add absolute values), so wiggling the scroll wheel counts too. It's practice, not precision.

---

## 3. The tutorial scripts

| # | Sunlight (Level 1) | Waits for | Lamplight (Level 2) | Waits for |
|---|---|---|---|---|
| 1 | Good morning, keeper | Next | The night watch | Next (no ships yet) |
| 2 | The Harbor Bulletin (ring on it; opens the drawer on phones) | Next | Swing the beam | 60° of swing (no ships yet) |
| 3 | A ship is coming (ring on it) | a ship stops at a buoy | Focus the light (ring on the slider on touch screens) | 20° of focus |
| 4 | Open its papers | papers opened | Light the ship (first ship released now) | 1.5 s lit |
| 5 | Check the papers (ring on them) | Next | Show them the rocks | a captain notices a rock |
| 6 | Your decision (ring on APPROVE) | approve or deny | Watch the crew | Next |
| 7 | Fees and fines (ring on the money) | Let's go! | The foghorn (ring on HORN) | the horn sounds |
| 8 | | | Bring them home | Let's go! |

Texts change on touch screens ("tap" instead of "click", no keyboard keys). The scripts are plain data in
`Core/Tutorial/Tutorial.cs`: edit a sentence there, and both the game and the tests pick it up.

**Design note (event-driven, like a UI test):** the runner never asks "where is the mouse?". It listens to the same events the game already
raises (`DossierOpened`, `Decided`, `RockNoticed`, `Sounded`) and reports them to `TutorialProgress`, which only advances if that's what the
current step waits for. Wrong-order actions are ignored safely: approving while still on "check the papers" just moves on.

## 4. Test it ✅

- [ ] First **Start the day**: the Sunlight card appears; the ring pulses around the bulletin, then the incoming ship.
      Captains never lose patience during the tutorial. Approve or deny → "Fees and fines" → **Let's go!**
- [ ] First **Light the lamp**: no ships until you've swung the beam (progress bar fills) and focused it; then a ship appears with a ring.
      Light it, light a rock ahead of it (glint), press Space / HORN.
- [ ] **Skip tutorial** hides it for good; **MENU → Replay the tutorials** brings it back (now, or at the next level start).
- [ ] Game view **390 × 844**: HUD in two rows next to MENU; BULLETIN button opens a bottom sheet; tapping a ship opens the papers as a
      bottom sheet with 52-unit buttons; level cards stacked; the tutorial card is under the HUD; the "turn your phone" tip shows, then hides.
- [ ] **844 × 390**: everything fits the short height: papers on the right, tutorial card on the left, summary and shop scroll.
- [ ] **1366 × 768** and **1920 × 1080**: looks like before (lg slightly narrower panels).
- [ ] Device Simulator (an iPhone with a notch): nothing under the Dynamic Island or the home bar, in either orientation.
- [ ] Level 2 on a phone size: storm pill hidden, HORN and WIDE↔FAR slider bottom-right, toasts above them, no "SPACE" label.
- [ ] Rotate (switch 390 × 844 ↔ 844 × 390 while playing): the layout and the camera FOV adapt instantly.

## 5. Common errors and fixes 🛠

| Symptom | Cause | Fix |
|---|---|---|
| No tutorial appears | Already completed (saved) | MENU → Replay the tutorials |
| Tutorial stuck on "A ship is coming" | All buoys busy / ships still sailing in | Wait: it continues when a ship stops at a buoy |
| Lamplight tutorial never releases a ship | You're on the swing/focus step | Swing the beam (mouse / drag / A-D) and focus (scroll / W-S / slider) |
| Phone layout doesn't change | ResponsiveLayout missing on *Settings* | Run the **Tutorials + phone layout** menu (re-running M8 alone removes it) |
| UI tiny on a 4K monitor in the editor | Editor reports 96 DPI with Windows scaling off | Expected; the layout uses logical px from the DPI the OS reports |
| PanelSettings scale changed after Play | Should be restored in OnDisable | Exit Play mode normally; if it stuck, set Scale Mode back to *Scale With Screen Size* (1920 × 1080, match 0.5) |
| Captain portraits huge/odd | An old `.portrait` orientation class | Copy again: orientation classes are `is-portrait` / `is-landscape` |
