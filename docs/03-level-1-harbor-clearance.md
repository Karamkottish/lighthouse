# Level 1: Harbor Clearance

**The idea (yours):** you are the lighthouse keeper *and* the port's clearance officer. Ships come in from the sea and
stop at the yellow **inspection buoys**. Click one and its papers pop up: what kind of ship it is (commercial
container ship, oil tanker, fishing trawler, passenger ferry, private yacht), **what it carries** (smartphones,
jet-engine turbine blades, crude oil, vaccines, tuna…), **the captain with a portrait**, **how many sailors** are aboard,
and **where it's heading**: docking at your port or just transiting through the bay. You **Approve** or **Deny**.
Correct calls earn money for upgrading your base later; wrong calls cost you.

**How you know what's right:** the **Harbor Bulletin** on the left lists today's date and the rules in force.
Every rule can be checked against the papers, so there's no guessing and no hidden information.

**New concepts:** UI Toolkit (**UXML ≈ HTML, USS ≈ CSS**), world-to-screen projection, raycast picking, events,
procedural content from seeds, saving with PlayerPrefs, and expected-value game balancing.

---

## 1. How a shift plays

```text
 ship spawns in the fog ──► sails to a free buoy ──► "!" marker: click it ──► read the dossier
                                                                                    │
                              ┌──────────── APPROVE (Y) ─────────────┬──── DENY (N) ┘
                              ▼                                       ▼
                   DOCK request → sails into the harbor        turns back north into the fog
                   TRANSIT     → sails north, then out west
```

- 3 buoys means up to 3 ships wait at once. Each captain's **patience** bar runs down (90 s in shift 1, 65 s in shift 3).
  If it runs out, they leave and you lose a little money.
- **Shift 1:** 6 ships. Rules: crew capacity, captain's license.
- **Shift 2:** 8 ships. New: cargo must fit the ship type (a cargo guide appears).
- **Shift 3:** 10 ships. New: the ship's name must match its registry, plus a **daily NOTICE** (one of:
  terminal closed for tankers or ferries · embargo on aircraft parts, electronics or vehicles · health quarantine on one flag nation).
- Money and the current shift are saved, so closing the game keeps your progress.

### The rules (exactly what `Regulations.Evaluate` checks)

| Rule | Applies to | How to check it in the dossier |
|---|---|---|
| Crew ≤ registered capacity | all ships | **Crew** vs **Registry certificate → capacity** |
| License not expired | all ships | **License expires** vs **Today** on the bulletin |
| Name matches registry (shift 3) | all ships | **Ship name** (top) vs **Registered name**: watch for two swapped letters, like "Nortehrn" vs "Northern" |
| Cargo fits ship type (shift 2+) | DOCK only | each manifest line vs the **cargo guide** (a trawler with avionics units is wrong) |
| Daily NOTICE (shift 3) | DOCK only | closed terminal / embargoed cargo / quarantined flag |

Transit ships aren't unloading anything, so only their papers (crew, license, name) matter. That's the
"transit or to my base" twist: the same tanker can be fine passing through but forbidden to dock.

### Money

| Outcome | Money |
|---|---|
| Approve a legitimate DOCK | + dock fee: container $150 · tanker $180 · ferry $120 · yacht $90 · trawler $60 |
| Approve a legitimate TRANSIT | + $40 toll |
| Deny a violator (caught) | + $50 bounty |
| Approve a violator | − $200 fine |
| Deny a legitimate ship | − $80 (lost business, complaint) |
| Captain gives up waiting | − $30 |

---

## 2. Do it

1. Copy (the script now also copies `Assets/UI`):
   ```powershell
   powershell -ExecutionPolicy Bypass -File "C:\Users\karam\OneDrive\Desktop\web-game\tools\copy-to-unity.ps1" -UnityProject "C:\Dev\Lighthouse\My project (1)"
   ```
2. Click into Unity and wait for the compile. The Console must have no red errors.
3. **Lighthouse → Level 1 · Harbor Clearance (inspect ships, earn money)**. It:
   - adds **Inspection Buoys** (3 anchorages, each with a floating yellow buoy with a glowing lamp),
   - adds **Level 1 - Harbor Clearance** (ClearanceDirector) linked to the Ship prefab, harbor and buoys,
   - creates `Assets/UI/LighthousePanelSettings` (scales the UI from a 1920×1080 design, like rem-based CSS) and the
     **Clearance UI** object (UIDocument + ClearanceUI),
   - switches off M2's test `ShipSpawner` (the director spawns ships now).
4. **Play.** Ships arrive in about 12 s. Click a ship (or its **!** marker), read the papers, and press **Y** or **N**.
5. To start over: select *Level 1 - Harbor Clearance* → right-click the **Clearance Director** component → **Reset Level 1 progress**, then replay.

### What was added

```text
Core/Clearance/  ShipTypes.cs (types, cargo catalog, fictional flags and ports)  ShipProfile.cs (the papers)
                 Regulations.cs (rules + Evaluate = truth)  ShipGenerator.cs  ClearanceLedger.cs (money)
                 ShiftPlan.cs (3 shifts)  PortraitGenerator.cs (SDF captain portraits)
Core/WaypointCaptain.cs   + stopAtEnd: ships anchor at a buoy
Game/Clearance/  ClearanceDirector.cs  ClearanceUI.cs  ShipIdentity.cs  ShipDressing.cs (5 ship looks)
Game/Ocean/FloatOnOcean.cs (buoys ride the waves)    Game/Ships/ShipController.cs + Vanish()
UI/              Clearance.uxml (≈ HTML)  Clearance.uss (≈ CSS)  LighthouseTheme.tss
Editor/          Level1SetupMenu.cs
```

All the rules, money and generation live in **pure C# (Core)**. The rules engine can be tested without opening Unity,
and I did exactly that (section 4).

---

## 3. The maths, with numbers

### Formula 1: why reading the papers pays (expected value per ship)

**Math.** With a violation rate p, average fee F̄, bounty B = 50, fine W = 200 and denial penalty D = 80:

```text
E[approve everyone]   = (1 − p)·F̄ − p·W
E[perfect inspector]  = (1 − p)·F̄ + p·B
E[coin flip]          = ½·[(1 − p)·F̄ − p·W] + ½·[p·B − (1 − p)·D]
```

**Measured** (3,000 generated ships per shift, using the real generator and ledger):

| Shift | p | Approve everyone | Perfect | Coin flip |
|---|---|---|---|---|
| 1 | 0.30 | **+$4.9** / ship | **+$82.2** | **−$17.5** |
| 2 | 0.35 | −$11.3 | +$77.8 | −$22.5 |
| 3 | 0.40 | −$33.1 | +$67.6 | −$30.4 |

The fine (W = 200) is set so that lazily approving everyone stops paying as violations get more common, while
careful inspection always earns about $70–80 a ship. Balancing a game with expected values is the same probability you know
from statistics, applied to fun.

### Formula 2: guaranteed-consistent ships (generate, then verify)

**Math.** A rejection sampler. Draw a legitimate ship, plant at most one violation, then accept only if
**Evaluate(ship) = ∅** (when we wanted a legitimate ship) or **≠ ∅** (when we wanted a violator); otherwise redraw.
If one attempt succeeds with probability q, the expected number of attempts is **1/q**.

**Code** (`ShipGenerator.Generate`)

```csharp
ShipProfile ship = GenerateLegit(regs);
if (violator && !PlantViolation(ship, regs)) continue;
int found = regs.Evaluate(ship).Count;
if (violator ? found >= 1 : found == 0) return ship;   // else: try again
```

**Result.** 0 inconsistent ships out of 27,000 across all shifts and seeds, and q ≈ 1 in practice. A legitimate ship is never
accidentally illegal (for example a tanker requesting to dock on a "terminal closed" day), so a correct decision always exists.

### Formula 3: putting a "!" above a 3D ship (world → screen projection)

**Math.** Move the point into camera space, then do the perspective divide:

```text
d = p − camera            x_c = d·right    y_c = d·up    z_c = d·forward
ndc_y = y_c / (z_c·tan(fov/2))          ndc_x = x_c / (z_c·tan(fov/2)·aspect)
panel_x = (ndc_x·½ + ½)·W               panel_y = (1 − (ndc_y·½ + ½))·H      (panels measure y from the top)
```

**Code:** `RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, world, camera)` does exactly this.

**Worked example.** Camera (0, 20, −36) pitched 22°, so forward = (0, −0.375, 0.927) and up = (0, 0.927, 0.375).
Marker point (2, 3.2, 22) (a ship at buoy B):
d = (2, −16.8, 58), giving x_c = **2**, y_c = −15.58 + 21.73 = **6.15**, z_c = 6.29 + 53.78 = **60.07**.
tan 25° = 0.466, so ndc_y = 6.15 / 28.0 = **0.220** and ndc_x = 2 / (28.0·1.778) = **0.040**.
On the 1920×1080 panel: (0.52·1920, 0.39·1080) = **(999, 421)**: just right of centre, upper half. ✓

### Formula 4: drawing a captain without image files (SDF anti-aliasing)

**Math.** For each pixel, compute its signed distance d to the shape's edge in pixels (negative = inside). Then
**coverage = clamp(0.5 − d, 0, 1)** and colour ← colour + (shape − colour)·coverage. For an ellipse,
d ≈ (|(p − c)/r| − 1)·min(rx, ry)·size.

**Worked example.** Face ellipse rx = 0.22, ry = 0.27 on a 128 px portrait, along the horizontal through its centre:

| u | \|p/r\| | d (px) | coverage |
|---|---|---|---|
| 0.715 | 0.977 | −0.64 | **1** (inside) |
| 0.720 | 1.000 | 0 | **0.5** (on the edge) |
| 0.725 | 1.023 | +0.64 | **0** (outside) |

That gives a soft edge about 1.3 px wide, smooth like vector art. Each captain is about 20 shapes (face, ears, hair, beard, eyes,
brows, nose, mouth, cap, glasses, pipe…), chosen from a seed, so the same captain always has the same face.

### Formula 5: spawning without crossing traffic

**Math.** Split the northern arc (±A, A = 50°) into n = 3 slices, one per buoy:
**bearing = −A + (2A/n)·(slot + 0.15 + 0.7·u)**, u ∈ [0, 1).

**Worked example.** Slot 2 (east buoy): −50 + 33.3·(2.15 … 2.85) = **21.7° … 45°**. Ships for the east buoy always come
from the north-east. In simulation, arriving ships stayed **≥ 12.5 u** from the other buoys and stopped within **0.8 u** of their own.

---

## 4. Verified before handing over

- **Rules engine:** 27,000 generated ships (3 shifts × 3 seeds × 3,000). 0 inconsistent. Planted violations spread evenly over the active rules.
- **Traffic:** 9 arrival bearings × 3 departure kinds. Every ship docked (13–22 s), transited (34–45 s) or turned back (17–20 s),
  stayed ≥ 10 u from the island and ≥ 4.3 u from the other buoys.
- **Portraits:** rendered an 18-face sample sheet and checked it (variety of skin tones, ages, beards, caps, glasses).
- **Code:** everything compiles against Unity 6.6's engine, UI Toolkit, Input System and URP assemblies.
  The UXML/USS can only be validated by Unity itself, so watch the Console on first import.

## 5. Test it ✅

- [ ] No red Console errors; no "Theme Style Sheet" warning.
- [ ] HUD at the top (shift, **$ money** in gold, ships processed). Bulletin on the left with today's date and rules.
- [ ] Ships of different **types** arrive: a dark-blue container ship with coloured container stacks, a red tanker with a pipeline,
      a small blue trawler with an orange A-frame, a white ferry with window bands, a white yacht with a sail.
- [ ] A grey **?** marker follows each approaching ship; it turns into a gold **!** when the ship stops at its buoy.
- [ ] Clicking the ship or the marker opens the **dossier**: badge, name, flag, a **portrait** in a gold ring, captain details,
      request, crew, registry certificate, manifest, and a draining patience bar.
- [ ] **Y / N** (or the buttons) decide. A toast explains *why* you were right or wrong. Money ticks up or down.
- [ ] Approved docking ships sail into the harbor; transit ships head north then west; denied ships turn back north.
- [ ] After the last ship, the **summary** shows correct/wrong/missed and earnings; the button starts the next shift.
- [ ] Stop and restart Play: the money and shift number are remembered.
- [ ] **Visual checklist:** UI in the logbook style (dark glass, brass rule), buoys bob on the waves with glowing lamps, and no default grey ships.

## 6. Common errors and fixes 🛠

| Symptom | Cause | Fix |
|---|---|---|
| No UI at all | UIDocument without PanelSettings or UXML | Re-run the Level 1 menu |
| UI shows but text is invisible or tiny | Theme missing | `LighthousePanelSettings` → Theme Style Sheet = `LighthouseTheme` |
| Clicking ships does nothing | Clicked while the ship was still approaching (grey ?) | Wait for the gold !; or the ship has no collider (re-run the M2 menu) |
| Clicking the dossier also "clicks" the sea | The pointer-over-UI check fails | Make sure the `Clearance UI` object is enabled; the root uses `picking-mode="Ignore"` |
| Ships pile up at sea and never arrive | Buoy slots full (3 waiting) | Decide on waiting ships, as intended |
| Old M2 ships still appear | ShipSpawner still active | The menu disables it; check that `ShipSpawner` is unticked |
| Money doesn't save in the browser | WebGL PlayerPrefs use IndexedDB and save asynchronously | We call `PlayerPrefs.Save()` after every decision; private browsing can block it |
| Portrait is blank | Texture created before Init | Use the menu-built scene; the portrait is made in `ShipIdentity.Init` |

---

**Next:** tell me **"Level 1 done"** (screenshots of a dossier are very welcome). After that, the natural next step is the
**Upgrade Shop** between shifts: spend your money on a bigger harbor, a radar that pre-flags suspicious ships, a faster clerk
(more patience), and a stronger lamp for Level 2 (Night Watch: guiding ships through fog and rocks with the beam).
