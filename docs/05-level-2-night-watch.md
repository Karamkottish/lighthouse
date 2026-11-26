# Level 2: Night Watch

**The idea:** the original lighthouse dream. It's night, the fog is thick and the bay is full of rocks. Ships come in from
the north, heading for the harbor. **Every captain is an AI that can only see what your beam lights up.** Rocks in the dark
are invisible to them; a ship left in the dark starts to **panic**, slows down, wanders, and eventually freezes. Your job: sweep and
focus the beam so each captain sees the rocks ahead in time, and keep the crews calm. Lose 3 ships and the night is lost.

**New concepts:** steering behaviours (Craig Reynolds' seek/avoid/wander), perception models, analytic ray casting,
state with hysteresis, procedural rocks, collision callbacks, and a title/level-select screen.

---

## 1. How a night plays

```text
 ship spawns in the northern fog ──► AI captain sails the route: offing → approach → berth
          │
          ├── its 7-ray sensor fan (±60°, 10 u) touches a rock
          │        └── only REGISTERED if that point is lit by your beam (or < 2.5 u away, or lightning)
          │                └── the captain remembers it (memory fades over ~4 s) and steers around it
          │
          ├── ship in your light → panic falls · ship in the dark → panic rises → slower, wobbly, frozen at 100%
          │
          ├── hits a rock or the island → WRECK (heels over, sinks, debris, camera shake) → −1 hull token
          └── enters the harbor mouth → SAVED: +$100, +$50 calm crew (average panic < 30%), +$25 close call
```

| Night | Ships | Max at once | Rocks | Fog |
|---|---|---|---|---|
| 1 | 4 | 1 | 6 | 0.016 |
| 2 | 6 | 2 | 9 | 0.018 |
| 3 | 8 | 2 | 12 | 0.020 |
| 4 | 10 | 3 | 14 | 0.022 |
| 5+ | +2 per night | +1 every 2 nights | +2 (max 22) | +0.002 (max 0.03) |

- **3 hull tokens** per night. Survive the night with no wrecks: **×1.5** on everything you earned.
- Lose all 3: the night restarts with **the same rocks** (same seed), and now you know where they are.
- Money is the **same purse as Level 1**, and the Upgrade Shop works here too. The **Fresnel lens** upgrade finally pays off:
  a bigger light budget means a longer beam at the same width.
- The **title screen** lets you pick **Day / Level 1** or **Night / Level 2**. A **LEVELS** button in each HUD brings you back.

**Controls (same as M1):** mouse or A/D to aim · scroll or W/S to focus (narrow = far, wide = near) · UPGRADE SHOP / LEVELS buttons.

**Reading the markers:** the circle above each ship is its crew's mood. **Cyan = calm → orange-red = panic**; it also
**pulses faster** as panic rises (so colour-blind players can read it). A **gold ring** means the ship is in your light right now.
**"!!"** means frozen: light them up until they recover.

## 2. Do it

1. Copy:
   ```powershell
   powershell -ExecutionPolicy Bypass -File "C:\Users\karam\OneDrive\Desktop\web-game\tools\copy-to-unity.ps1" -UnityProject "C:\Dev\Lighthouse\My project (1)"
   ```
2. Click into Unity and wait for the compile.
3. **Lighthouse → Level 2 · Night Watch (+ level select)**. It re-runs Level 1 and the shop setup (so everything is current), then:
   - adds a **Rock** material (wet, dark; it glints cold blue when a captain notices a rock in your beam),
   - marks the island and its boulders as **wreck hazards**,
   - adds **Level 2 - Night Watch** (NightWatchDirector + Rock Field) and **Night Watch UI** (HUD, panic markers, shop),
   - adds **Level Select** (title screen) and switches all level objects **off** in the scene: nothing runs until you pick a level,
   - puts the Bay scene in the build list (needed for "back to level select").
4. **Play** → **Light the lamp**. Night 1: 4 ships, one at a time.
5. Reset: select *Level 2 - Night Watch* → right-click **Night Watch Director** → **Reset Level 2 progress**.

### Files

```text
Core/NightWatch/  BeamSector.cs (lit test, Obstacle, ray–circle, hull clearance)
                  CaptainBrain.cs (ObstacleMemory, PanicModel, CaptainBrain, CaptainSenses)
                  NightPlan.cs (NightSettings, NightPlan, NightScore, RockFieldGenerator, RockMesh)
Game/NightWatch/  NightShip.cs  NightWatchDirector.cs  RockField.cs (+ WreckHazard)  NightWatchUI.cs  LevelManager.cs
Game/Upgrades/    IUpgradeShopBackend.cs  UpgradeShopUI.cs (now serves both levels)
UI/               NightWatch.uxml/.uss  LevelSelect.uxml  UpgradeShop.uxml (shop "partial")
Editor/           Level2SetupMenu.cs
```

---

## 3. The maths, with numbers

### Formula 1: is this point in the light? (circular sector test)

**Math.** Point P, lamp L, beam direction **d** (unit), spread θ, reach R:

```text
lit  ⇔  |P − L| ≤ R   and   (P − L)·d / |P − L|  ≥  cos(θ/2)
```

There's no `acos`: comparing cosines is equivalent (cos decreases on 0…180°) and much cheaper.

**Worked example.** Beam bearing 30° (d = (0.5, 0.866)), spread 40°, R = 28.3. Rock at (10, 15):
|P − L| = 18.03 ≤ 28.3 ✓; dot = (5 + 12.99)/18.03 = **0.998** ≥ cos 20° = **0.940** ✓, so it's **lit** (3.7° off the axis).
At (20, 5): dot = (10 + 4.33)/20.6 = 0.695 < 0.940, so it's **dark** (46° off the axis).

### Formula 2: what does a sensor ray hit? (ray–circle intersection)

**Math.** Ray o + t·d (unit d), circle (c, r). Solve |o + t·d − c|² = r²:

```text
b = d·(o − c)      k = |o − c|² − r²      t = −b − √(b² − k)     (miss if b² − k < 0)
```

**Worked example.** Ship at (0, 0), ray straight ahead d = (0, 1), rock at (1, 6) with r = 1.5:
o − c = (−1, −6), b = −6, k = 1 + 36 − 2.25 = 34.75, b² − k = 1.25, so **t = 6 − 1.118 = 4.88**. The ray touches the rock 4.88 u ahead.
Then: is the point (0, 4.88) lit (formula 1)? Is 4.88 < 2.5? Only if one of those is true does the captain *see* it.

### Formula 3: a fading memory

**Math.** Each remembered rock has confidence c: set to 1 when seen, then **c ← c − Δt / 4 s**, forgotten at 0.
Avoidance is weighted by c, so a rock lit 3 s ago still matters at 25%, and after 4 s the captain has forgotten it.
That's why you can't light a rock once and move on: you have to keep the captain's picture fresh until they're past.

### Formula 4: steering = seek + avoid + wander

**Math** (per decision, 10 Hz):

```text
seek    s = unit vector to the next waypoint
avoid   for each remembered rock in the corridor ahead:
          w = confidence · (1 − clear/10)² · 3
          a += w·(side away from the rock) − w/2·(unit vector to the rock)
desired = bearing(s + a) + panic · 40° · wander(t)
wander(t) = 0.6·sin(0.7t + φ) + 0.4·sin(1.9t + 2φ)        (smooth, never repeats exactly, φ per captain)
rudder  = clamp(Δheading / 30°, −1, 1)                       (the M2 P-controller)
throttle = 1 · (1 − 0.4|rudder|) · (1 − 0.55·panic), ≤ 0.45 near a known rock, ≥ 0.3
```

**Worked example.** A remembered rock 4 u ahead (clear = 4), slightly to starboard, confidence 1:
w = 1 · (1 − 0.4)² · 3 = **1.08**, so the sideways push to port (1.08) beats the unit-length seek vector. The ship turns away
decisively, then the seek vector takes over again as the rock falls behind (and out of the 10 u look-ahead).

### Formula 5: panic, with hysteresis

**Math.** dP/dt = +0.10 in the dark (+0.15 more if a known rock is close ahead), −0.35 in the light. P ∈ [0, 1].
At **P = 1 the crew freezes**, and stays frozen until **P < 0.75**.

**Worked example.** From calm, a ship left in the dark reaches full panic in **10 s**. Your beam then needs (1 − 0.75)/0.35 = **0.7 s**
to unfreeze it and about 3 s to calm it completely. Hysteresis (two different thresholds) stops a ship at P ≈ 1 from flickering
between frozen and moving every frame, the same trick a thermostat uses.

### Formula 6: did it really need the light? (simulation results)

Before writing any Unity code, the same Core classes ran in a simulation (20 rock fields per night × 6 ships, with real ship handling):

| Keeper | Night 1 | Night 3 | Night 5 |
|---|---|---|---|
| Every rock lit (perfect) | 100% docked | 100% | 100% |
| Lit half the time | 96% | 95% | 93% |
| Never lit | **0%** (86% frozen, 14% wrecked) | 0% | 0% |

So the rock fields are always solvable, and the beam is what solves them.

### Formula 7: procedural rocks (jittered icosphere)

**Math.** Start from an icosahedron (12 vertices, 20 faces), split every triangle into 4 (80 faces), push each vertex
outward by a seeded factor **0.72–1.22**, squash vertically, rotate randomly, and sink it slightly. Each face gets its own 3 vertices,
so the normals are flat and the facets catch the beam like wet stone. That's ~80 triangles per rock, so 22 rocks is under 2k triangles.

### Formula 8: placing rocks fairly (rejection sampling with a gap)

**Math.** Draw a random (x, z, r); reject it if it's within 9.5 u of the island, beyond 40 u (the spawn arc), within 4.5 + r of the harbor channel,
or if **|Pᵢ − Pⱼ| < rᵢ + rⱼ + 5** for any existing rock (a 5-unit gap, so a ship always fits between). Repeat until there are N rocks.
Measured: night 1–5 always got all 6/9/12/14/16 rocks placed.

### Formula 9: scoring

```text
docked: 100 + 50·[average panic < 0.3] + 25·[closest hull–rock clearance < 1.5]
night won with 0 wrecks: + ½ · earned        (×1.5)
```

**Worked example.** Night 1, four ships docked, all calm, one close call: 4·150 + 25 = 625, perfect, so **+312 bonus = $937**.

---

## 4. Test it ✅

- [ ] Play: the **title screen** shows LIGHTHOUSE, the two level cards with your progress, and your savings.
- [ ] **Light the lamp**: night falls (moon, fog, rain), dark wet rocks dot the bay, the HUD says NIGHT 1 · Hulls 3/3 · Saved 0/4.
- [ ] A ship appears in the northern fog with a **cyan** marker. Leave it in the dark: the marker turns orange-red and pulses faster;
      the ship slows and wobbles; eventually **"!!"** and it stops.
- [ ] Put the beam on it: **gold ring**, the marker cools down, the ship moves again.
- [ ] Light the rocks ahead of it: they **glint** blue when the captain notices them, and the ship steers around them.
      (Gizmos on: the captain's 7 rays: **green** = sees a rock, **grey** = hits a rock it can't see.)
- [ ] Let one hit a rock: it heels over and sinks with spray, the camera shakes, Hulls 2/3, red toast.
- [ ] Docked ships: green toast with the reward and any calm / close-call bonus. Money ticks up.
- [ ] After the last ship: the **summary** (saved, wrecked, earned, perfect bonus) → Next night / Retry, shop, Back to level select.
- [ ] **UPGRADE SHOP** works at night too; buying the **Fresnel lens** makes the beam visibly reach further.
- [ ] **LEVELS** → back to the title screen; Level 1 still plays as before (day, buoys, dossiers).
- [ ] Visual checklist: night palette (cold environment, warm light only from lights), rocks are dark and wet, no default grey, FPS fine.

## 5. Common errors and fixes 🛠

| Symptom | Cause | Fix |
|---|---|---|
| Nothing happens after pressing Play | Expected: the title screen waits for you | Click a level card |
| Title screen missing; both levels run at once | The Level 2 menu wasn't run (level objects not switched off) | Run **Lighthouse → Level 2 · Night Watch** |
| "Back to level select" errors: scene not in build settings | Build list missing | Re-run the Level 2 menu (it adds Bay to the list) |
| Rocks are pink | No Rock material in the ship material set | Re-run the Level 2 menu (it rebuilds the palette, now with Rock) |
| Ships drive straight into lit rocks | The beam isn't reaching them, or memory faded | Keep the beam on them until the ship is past; narrow the beam for distance |
| Every ship freezes immediately | Panic rises while dark, by design | Sweep the beam across each ship regularly; focus wide when ships are near |
| Ships never wreck on the island | Island/boulders lack WreckHazard | The menu adds it; re-run it |
| Shop button does nothing at night | UpgradeShopUI missing on Night Watch UI | Re-run the Level 2 menu |
