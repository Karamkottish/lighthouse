# L1½: Upgrade Shop, realistic 3D ships, and the Windows PC version

**Three things in this step:**
1. **Upgrade Shop**: spend the money you earn in Level 1. Upgrades change the rules (fees, patience, fines, buoys) and are
   **built in the harbor** in 3D (cranes, a lounge, an antenna, a coast guard cutter).
2. **Realistic ships**: no more cubes. Every hull is **lofted** from real cross-sections, the way naval architects
   draw lines plans, and each ship type gets a realistic layout: container bays, tanker pipelines, ferry decks, trawler gantry, yacht rig.
   Each has navigation lights (red = port, green = starboard), a spinning radar, and lifeboats.
3. **PC desktop**: the same project builds as a Windows `.exe` with one menu click.

---

## 1. Do it

1. Copy (already done for you this session):
   ```powershell
   powershell -ExecutionPolicy Bypass -File "C:\Users\karam\OneDrive\Desktop\web-game\tools\copy-to-unity.ps1" -UnityProject "C:\Dev\Lighthouse\My project (1)"
   ```
2. Click into Unity and wait for the compile. The Console must have no red errors.
3. **Lighthouse → L1½ · Upgrade Shop + realistic ships**. It:
   - rebuilds Level 1 with **5 inspection buoys** (the outer two unlock with an upgrade),
   - creates a material for every ship paint (`Assets/Materials/M_Ship_*`): hull colours, red antifouling, black boot-top,
     white superstructure, glass, teak, container colours, and glowing navigation lights,
   - builds the **Base Upgrades** in the harbor (a concrete quay next to the east pier, 3 cranes, 2 lounge stages, an antenna,
     a coast guard cutter) as saved meshes in `Assets/Generated`. They start hidden until you buy them.
   - adds the shop UI and wires everything to the Clearance Director,
   - sets the PC render asset to 4× MSAA (smoother edges in the Windows build).
4. **Play.** Ships are now realistic models. Click **UPGRADE SHOP** in the top bar (the game pauses).
   For testing: select *Level 1 - Harbor Clearance* → right-click **Clearance Director** → **Cheat: add $1000**.

## 2. The shop

| Upgrade | Levels and price | Effect | What appears in 3D |
|---|---|---|---|
| Extra inspection buoy | $300, $600 | 4, then 5 buoys: more ships can wait, fewer give up | a new floating buoy west, then east |
| Container cranes | $250, $500, $900 | +15% dock fees per level | a red ship-to-shore crane per level on the piers |
| Captains' lounge | $200, $450 | +25% patience per level | an office with a porch, then a glazed upper floor and flag |
| Port records terminal | $400 | the dossier shows "valid for N more days" / "EXPIRED N days ago" | an antenna mast with a dish |
| Coast guard cutter | $700 | wrong-approval fine $200 → $100 | a white cutter with a racing stripe and a spinning radar, moored by the quay |
| Fresnel lens | $350, $700 | +20% light budget per level (longer beam for Level 2) | the lantern glows brighter |

New buildings **pop** into place with a little overshoot (formula 6). Money and upgrade levels are saved (PlayerPrefs).
"Reset Level 1 progress" on the director now also resets upgrades.

## 3. Windows PC version

**Yes, the game runs on desktop.** Unity builds the same project for many platforms, and your install already has
**Windows Build Support (Mono, x64)**.

- **One click:** **Lighthouse → Build · Windows PC (.exe)**. It writes `Builds/Windows/Lighthouse.exe` (inside the project folder)
  and opens the folder. Copy the whole `Builds/Windows` folder to share it (the `.exe` needs its `_Data` folder next to it).
- What changes on PC: the **PC** quality level is used (real-time shadows from ships and buildings, 4× MSAA),
  it runs borderless full screen at 1920×1080 by default (**Alt+Enter** toggles windowed), and a **Save & quit to desktop** button
  appears on the shift summary. Saves go to the Windows registry instead of the browser.
- The build switches the editor to the Windows platform. To go back to web development:
  **File → Build Profiles → Web Dev → Switch Profile**.
- By hand: File → Build Profiles → **Windows** → Switch Platform → **Build**.

---

## 4. The maths, with numbers

### Formula 1: lofting a hull (waterline curve × section shape)

**Math.** Along the length (s = 0 at the stern, 1 at the bow), the waterline half-breadth is

```text
w(s) = transom + (1 − transom)·smoothstep(s / sternRun)    s < sternRun         (stern narrows to the transom)
w(s) = 1                                                    up to bowStart       (parallel midbody)
w(s) = √(1 − u^p),  u = (s − bowStart)/(1 − bowStart)       towards the bow      (elliptic entrance)
```

Across each section, the half-width at height y (t = (y + draft)/draft, from the keel) is a **superellipse**:
**x = w(s)·(B/2)·(1 − (1 − t)ⁿ)^(1/n)**. Large n gives a boxy cargo hull; n ≈ 2 gives a round yacht hull.

**Code** (`HullGenerator.WidthFactor`, `SectionShape`)

```csharp
float u = (s - h.BowStart) / (1f - h.BowStart);
return (float)Math.Sqrt(Math.Max(0.0, 1.0 - Math.Pow(u, h.BowPower)));
// …
return (float)Math.Pow(1.0 - Math.Pow(1.0 - t, n), 1.0 / n);
```

**Worked example** (container ship: B = 0.86, draft 0.2, bowStart 0.66, p = 2.2, n = 5), at s = 0.8:
u = 0.412, u^2.2 = 0.142, so w = √0.858 = **0.926** and the half-breadth is 0.926 · 0.43 = **0.398**.
At y = −0.1 (t = 0.5): (1 − 0.5⁵)^0.2 = **0.994**, so x = 0.396 (nearly full width: flat sides).
Near the keel, y = −0.19 (t = 0.05): (1 − 0.95⁵)^0.2 = **0.743**, so x = 0.296 (the rounded bilge turning into a flat bottom).
On top of that: a **sheer** line (the deck rises towards the bow), a straight **raked stem**, **flare** (bow sections widen
towards the deck), a flat **transom**, and paint bands whose edges are mesh rows, so the waterline stripes are razor-sharp.

### Formula 2: cosine station spacing (detail where the shape changes)

**Math.** s_i = ½ − ½·cos(π·i / (N − 1)).

**Worked example** (N = 36): the first gap is ½(1 − cos(π/35)) = **0.002** of the length; a middle gap is ≈ π/70 = **0.045**,
**22× larger**. The bow and stern, where the curvature is, get the vertices, while the straight midbody gets few.

### Formula 3: big ships turn wide

**Math.** Top speed v = thrust / 0.5 (water drag), and the turning radius is **R = v / ω**.

| Type | Turn rate | Top speed | R | R / length |
|---|---|---|---|---|
| Container ship | 28°/s | 3.0 | **6.1** | 1.2 |
| Oil tanker | 24°/s | 2.6 | **6.2** | 1.1 |
| Passenger ferry | 30°/s | 3.4 | **6.5** | 1.5 |
| Fishing trawler | 38°/s | 2.8 | **4.2** | 1.8 |
| Yacht | 42°/s | 3.2 | **4.4** | 1.6 |

These wide turns broke a route: in simulation, docking ships from the east buoys swung their 5.8-unit hulls into ships
waiting at neighbouring buoys (clearance −0.9). Fix: ships east of the island first take a **south lane** (z = 10), below
the buoy line. After the fix, a hull-vs-hull simulation of **5 types × 5 buoys × 2 arrival bearings × 3 exits** passes:
all park within 2.5 u, and stay clear of other ships, the island and the pier walls.

### Formula 4: is an upgrade worth it? (payback time)

**Math.** payback (shifts) = cost / extra income per shift.

**Measured** (20,000 generated ships per shift, perfect inspector): dock fees average about $48–55 per ship, so cranes level 1
(+15%) earns **+$49 / +$62 / +$72** in shifts 1 / 2 / 3. That's a payback of **250 / ≈60 ≈ 4 shifts**.
The coast guard ($700) saves $100 per wrong approval, so it pays off after **7 mistakes**.
Everything in the shop costs **$5,350**, and a perfect Level 1 run (3 shifts) earns **$1,868**: about **three** runs to buy it all.

### Formula 5: faces always point outward (winding from a hint)

**Math.** Unity draws a triangle's front side where its vertices appear clockwise. Its normal is n = (b − a) × (c − a).
Each face is given the direction it *should* face; if **n · outward < 0**, two vertices are swapped.

**Code** (`MeshData.Tri`)

```csharp
Vector3 n = Vector3.Cross(Vertices[b] - Vertices[a], Vertices[c] - Vertices[a]);
if (Vector3.Dot(n, outward) < 0f) (b, c) = (c, b);
```

**Check.** Every model was rendered with back-face culling in a test renderer before coming to Unity: no holes, no inside-out faces.

### Formula 6: the "built!" pop (ease-out-back)

**Math.** f(x) = 1 + c₃(x − 1)³ + c₁(x − 1)², c₁ = 1.70158, c₃ = c₁ + 1, scaled over 0.7 s.

**Worked example.** f(0) = **0**, f(0.5) = **1.088**, f(0.75) = 1.064, f(1) = 1. The peak overshoot is **10%**: the building grows
slightly too big and settles back.

### Formula 7: triangle budget

| Model | Triangles |
|---|---|
| Container ship | 2,722 |
| Oil tanker | 2,526 |
| Passenger ferry | 2,010 |
| Coast guard cutter | 1,486 |
| Fishing trawler | 1,414 |
| Yacht | 1,350 |
| Crane | 224 |

Worst case: 5 container ships (13.6k) + the ocean (64.8k) ≈ 78k, just inside the 80k WebGL budget. On PC there's plenty of headroom.
Each ship uses one sub-mesh per paint (about 10–15 draw calls), and the radar is a separate small mesh so it can spin.

---

## 5. Test it ✅

- [ ] No red Console errors after the compile and after running the L1½ menu.
- [ ] Ships look like real vessels: **container ships** with colourful stacked boxes and an aft bridge house; **tankers** with a red or
      black hull, green deck, pipelines and yellow hatches; **ferries** with white decks, window bands, orange lifeboats and twin funnels;
      **trawlers** with a forward wheelhouse, yellow A-frame and net drum; **yachts** with a teak deck, mast and two sails.
- [ ] Hulls show a **red antifouling** bottom and a **dark boot-top** stripe when they roll; ships sit *in* the water.
- [ ] Radars spin; red and green sidelights are on the correct sides (red = port = left when facing the bow).
- [ ] Big ships turn wider than yachts; ships east of the island take the south lane when docking.
- [ ] **UPGRADE SHOP** opens (game paused), shows your money, 6 cards with level pips and prices; unaffordable ones are greyed out.
- [ ] Buying cranes builds a crane on a pier with a pop; dock fees in the next toast are 15% higher.
- [ ] Buying a buoy: a new buoy appears west (then east), and ships start using it.
- [ ] Records terminal: the dossier shows a blue "valid for N more days" or a red "EXPIRED N days ago".
- [ ] Coast guard cutter: bobs on the waves by the quay; a wrong approval now costs $100.
- [ ] **Lighthouse → Build · Windows PC (.exe)** produces `Builds/Windows/Lighthouse.exe`, which runs full screen with shadows. Quit works.
- [ ] Visual checklist (style guide): palette materials only, nothing default grey, FPS still well above 60.

## 6. Common errors and fixes 🛠

| Symptom | Cause | Fix |
|---|---|---|
| Ships are pink | Ship material set missing | Run the L1½ menu (not just the Level 1 menu) |
| Ships still look like boxes | Same: no material set, so the placeholder shapes are kept on purpose | Run the L1½ menu |
| Upgrade buildings disappear after reopening the scene | Meshes not saved | They're saved in `Assets/Generated`; re-run the menu if that folder was deleted |
| The shop button does nothing | `UpgradeShopUI` missing on *Clearance UI* | Re-run the L1½ menu |
| The game stays frozen | The shop closed without resetting time (e.g. the object was disabled) | Re-open and close the shop, or stop and replay |
| The Windows build fails: "Switching to Standalone is disabled" | Windows support module missing | Unity Hub → Installs → ⚙ → Add modules → Windows Build Support (Mono) |
| After building, Web looks different | The editor is now on Windows/PC quality | File → Build Profiles → Web Dev → Switch Profile |
| The `.exe` won't start when copied alone | `Lighthouse_Data` folder missing | Always copy the whole `Builds/Windows` folder |
