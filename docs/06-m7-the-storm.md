# M7: The Storm

**The idea:** Level 2 gets weather, and it gets worse every night. Rain thickens and slants with the wind. From night 2 a
**current** runs across the bay and pushes every ship sideways. Captains lean into it, but a frozen crew just drifts,
maybe onto the rocks. From night 4 **lightning** strikes. Each flash lights the whole bay, and for half a second every
captain sees every rock. Then the **thunder** rolls in a few seconds later, shakes the camera and startles the crews.
The beam also gets its real look: a hand-written **volumetric shader** with soft sides, drifting mist and rain streaks
that only show inside the light.

**New concepts:** relative velocity (drag in moving water), the crab angle (vector decomposition), Poisson processes
(random events in time), exponential decay envelopes, the speed of sound, fractals by midpoint displacement, view-dependent
shading (|N·V|), procedural value noise in a shader, global shader variables, and MaterialPropertyBlocks.

---

## 1. What changes, night by night

| Night | Rain | Current | Lightning (average gap) | Waves |
|---|---|---|---|---|
| 1 | light (500/s) | none | none | ×1.10 |
| 2 | 800/s | 0.15 m/s | none | ×1.20 |
| 3 | 1000/s | 0.25 m/s | none | ×1.35 |
| 4 | 1200/s | 0.30 m/s | every ~22 s | ×1.45 |
| 5+ | heavy (1400/s) | +0.03 per night (max 0.45) | 3 s more often per night (min 10 s) | +0.05 (max ×1.70) |

The current always runs **across** the ships' north → south route, towards the east or the west (it's seeded with the
rocks, so a retried night has the same weather). The HUD's new pill shows tonight's weather, e.g.
*"Rain · current 0.30 m/s → E · lightning"*, and turns white while lightning lights the bay.

```text
 storm clock ──► current(t) ──► OceanSurface.Current ──► every ShipController: drag relative to the water
     │                                   └────────────► every CaptainBrain: lean into it (crab angle)
     ├────────► rain rate + slant, beam mist drift (global shader vars)
     └────────► LightningSchedule ──► strike! ──► sky + moon flash (TimeOfDay.SetFlash), bolt (LightningBoltView)
                                         │      └► director.Lightning = true for 0.5 s ──► captains see every rock
                                         └──(d / 343 m/s later)──► thunder: camera trauma + panic startle
```

## 2. Do it

1. Copy:
   ```powershell
   powershell -ExecutionPolicy Bypass -File "C:\Users\karam\OneDrive\Desktop\web-game\tools\copy-to-unity.ps1" -UnityProject "C:\Dev\Lighthouse\My project (1)"
   ```
2. Click into Unity and wait for the compile. The **Console must show no shader errors** for `Lighthouse/BeamVolume` and `Lighthouse/Glow`.
3. **Lighthouse → M7 · The Storm (weather + volumetric beam)**. It re-runs the Level 2 setup (so everything is current), then:
   - switches **M_BeamCone** to the `Lighthouse/BeamVolume` shader (same mesh, same fade texture),
   - creates **M_Lightning** (`Lighthouse/Glow`, colour `#C9D6FF` × 6 for bloom),
   - adds **Storm** (StormDirector + Lightning Bolt) inside *Level 2 - Night Watch*, so it only runs at night.
4. **Play** → **Night Watch**. Night 1 is light rain only.
5. **See the storm now:** in Play mode select *Level 2 - Night Watch → Storm*, right-click the **Storm Director** header and pick
   **Test: start night 4** (or **night 8**, the full storm) and **Test: lightning strike now**.
   ⚠ Starting a night saves it as your progress. To reset: *Night Watch Director* → **Reset Level 2 progress**.

### Files

```text
Core/NightWatch/Storm.cs      StormSettings, StormPlan, StormCurrent, LightningStrike, LightningSchedule, LightningBolt
Core/ShipMath.cs              + CrabBearing (formula 2)
Core/NightWatch/CaptainBrain.cs  + SetCurrent, crab steering, track-based look-ahead; PanicModel.Startle
Game/NightWatch/StormDirector.cs  runs the weather; test context menus
Game/Environment/LightningBoltView.cs  LineRenderers + MaterialPropertyBlock
Game/Environment/TimeOfDay.cs  + SetFlash(k)
Game/Ocean/OceanSurface.cs     + Current
Game/Ships/ShipController.cs   drag and keel relative to the water; WaterSpeed
Game/NightWatch/NightShip.cs, NightWatchDirector.cs (Storm), NightWatchUI.cs (storm pill + toast)
Shaders/BeamVolume.shader  Shaders/Glow.shader
UI/NightWatch.uxml/.uss       storm pill
Editor/M7StormSetupMenu.cs     (Level2SetupMenu.Build is now reusable)
```

---

## 3. The maths, with numbers

### Formula 1: drag in moving water

**Math.** Water drag acts on the velocity **relative to the water**, not relative to the ground. With current **u** and drag rate c:

```text
m·dv/dt = F_thrust − c·m·(v − u)
```

With no thrust, v → **u**: a ship drifts exactly with the water. From rest, **v(t) = u·(1 − e^(−c·t))**, and the distance drifted is
**x(t) = u·(t − (1 − e^(−c·t))/c)**. The top speed *through the water* is still thrust / c, so nothing changes on a calm day.

**Code.** Unity's Linear Damping already applies −c·v, so we add the missing +c·u:

```csharp
if (current.sqrMagnitude > 0f) rb.AddForce(current * (rb.linearDamping * rb.mass));
// …and the keel only resists sliding THROUGH the water:
float vLat = Vector3.Dot(rb.linearVelocity - current, right);
```

**Worked example.** c = 0.5 /s, night 7 current u = 0.39 m/s. A crew freezes: after 2 s it drifts at 0.39·(1 − e⁻¹) = **0.25 m/s**,
after 6 s at **0.37 m/s**. In 10 s it has drifted 0.39·(10 − (1 − e⁻⁵)/0.5) = 0.39·8.01 = **3.1 m**, and in 30 s **10.9 m**.
A rock 3 m downstream is a real threat. That's why freezing is dangerous from night 2 on.

### Formula 2: the crab angle (lean into the current)

**Math.** The captain wants to travel along the unit direction **g**. Split the current into the part along g (it only changes
speed) and the part across it, **u⊥ = u − (u·g)·g** (it pushes you off the line). Point the bow partly into it:

```text
h = g·√(1 − |u⊥/v|²) − u⊥/v          (v = speed through the water; |u⊥/v| capped at 0.7 ≈ 44°)
crab angle α = asin(|u⊥| / v)
```

Then v·h + u is parallel to g: the ship's *track* goes where it wants, even though its bow points elsewhere.

**Code.** `ShipMath.CrabBearing(gx, gz, ux, uz, v)`; the captain calls it on its combined seek + avoid direction.

**Worked example.** Going south, g = (0, −1); current u = (0.39, 0) towards the east; v = 2 m/s.
u·g = 0, so u⊥ = (0.39, 0); u⊥/v = (0.195, 0); √(1 − 0.195²) = 0.981; **h = (−0.195, −0.981)**, bearing **191.2°**, i.e. 11.2° west of
south. Check: v·h + u = (−0.39 + 0.39, −1.962) = **(0, −1.96)**, straight south ✓. A slow tanker at v = 1.2 must crab 19°.

**Look along the track, not the bow.** A crabbing ship's bow points 10–20° away from where it's actually going, so the captain
now checks for rocks along its **track** (bow·v + u). A rock dead ahead on the track could otherwise sit outside the bow's corridor.

> **Measured, not guessed.** Two "obvious" improvements were tried in the simulation and *removed*: a wider safety margin in a
> current (more rocks entered the corridor, so ships swerved more and wrecked more) and "never slow down in a current" (more speed
> means a wider turning circle, which also caused more wrecks). The simplest version won.

### Formula 3: gusts

**Math.** The current breathes. Its speed and direction are slow sums of sines (smooth, deterministic, never quite repeating):

```text
speed(t)   = U · (1 + 0.17·sin(0.27t + φ) + 0.08·sin(0.83t + 2φ))       → between 0.75·U and 1.25·U
bearing(t) = B + 10°·sin(0.11t + 3φ)                                     → ±10°
```

**Worked example.** Night 4, U = 0.30: the current ranges **0.225–0.375 m/s**. The slow gust has a period of 2π/0.27 = **23 s**,
the quick one 7.6 s, and the swing in direction 57 s. You feel it as calm spells and pushes, not jitter.

### Formula 4: when does lightning strike? (a Poisson process)

**Math.** Strikes are independent random events at an average rate λ = 1 / T̄. The waiting time between them is **exponential**,
and we sample it by inverting its CDF, F(t) = 1 − e^(−λt):

```text
Δt = −ln(1 − u) · T̄          u uniform in [0, 1)
P(no strike for t seconds) = e^(−t / T̄)
```

It's **memoryless**: having waited 20 s doesn't make a strike any more "due", so the player can't time it. (Clamped to ≥ 4 s so
strikes don't stack; the first never comes in the opening 8 s.)

**Worked example.** Night 4, T̄ = 22 s. u = 0.5 → Δt = 22·ln 2 = **15.2 s** (the *median* gap). u = 0.9 → 22·ln 10 = **50.7 s**.
The chance of 30 s without lightning is e^(−30/22) = **26%**.

### Formula 5: the flash (stacked exponential strokes)

**Math.** A real strike is 2–4 **return strokes** a few tenths of a second apart. Each one glows and fades with time constant τ = 0.15 s:

```text
b(t) = min(1, Σᵢ sᵢ · e^(−(t − tᵢ)/τ))     over the strokes that have started (tᵢ ≤ t)
```

b drives the moon's intensity (+2.4 at the peak), the sky and fog colours, and the bolt's glow. Gameplay uses a simpler rule:
**every captain sees every rock for 0.5 s after the strike** (the flash plus the afterimage).

**Worked example.** Strokes at 0, 0.10, 0.22 s with strengths 1, 0.7, 0.6:
t = 0.10 → e^(−0.67) + 0.7 = 1.21 → **1** (clamped). t = 0.30 → 0.135 + 0.184 + 0.352 = **0.67**. t = 0.60 → 0.018 + 0.025 + 0.048 = **0.09**.
The captains sense at 10 Hz, so the 0.5 s window gives **5 scans**. Every rock they see is remembered for ~4 s (M5's fading memory),
so one flash keeps them safe for about **4.5 s**.

### Formula 6: thunder

**Math.** Light arrives instantly; sound travels at **343 m/s**, so the delay is d / 343 ≈ **2.9 s per km** ("count the seconds,
divide by 3"). Strikes land 0.5–3 km away. With closeness k = 1 − (d − 0.5)/2.5:

```text
delay = 1000·d / 343 s       camera trauma = 0.15 + 0.45·k²       panic startle = 0.12·k
```

**Worked example.** d = 1 km: delay **2.9 s**, k = 0.8, trauma = 0.15 + 0.29 = **0.44**. CameraSway shakes by trauma², so the peak is
0.19 × 2.5° = **0.48°**. Panic rises by **0.096**. A crew already at 0.95 panic tips over 1.0 and **freezes**. So lightning helps
(the flash shows the rocks) and hurts (the thunder scares the nervous crews you've left in the dark).

### Formula 7: the bolt (midpoint displacement, a fractal)

**Math.** Start with one segment from the cloud to the sea. Repeat n times: split every segment at its midpoint and push the
midpoint sideways by a random amount in [−D, D], then **halve D**. That gives **2ⁿ + 1** points. Halving makes the result look
the same at every zoom level (self-similar, like a coastline). One or two shorter branches fork off the upper part.

**Worked example.** A 60 m bolt, roughness 0.18, n = 6: the first push is up to 10.8 m, then 5.4, 2.7, 1.35, 0.68, 0.34 m,
for **65 points**. The big early pushes give the overall zig-zag; the small late ones give the crackle.

### Formula 8: the volumetric beam shader

**Math.** For each pixel of the cone:

```text
along  = fade texture(v)                         (M1: soft at the glass, dies out far away)
edge   = |N·V|^p                                 (p = 2.2: soft sides)
core   = 1 + 0.8·|N·V|^8                         (a brighter centre line)
mist   = lerp(1, 0.35 + 1.3·noise(P·s − wind·t), 0.5)
streak = smoothstep(0.72, 0.95, noise(7x, 0.35y + 9t, 7z)) · rain
colour = beamColour · along · edge · (core·mist + 2.5·streak)          (added to the screen: Blend One One)
```

**Why |N·V|?** Looking straight through the cone's wall, the normal faces you (N·V ≈ 1). At the silhouette you graze the wall
(N·V ≈ 0). Fading by it turns the hard mesh outline into a soft glow, like real light in air.
**Value noise:** a pseudo-random number at each integer grid point, smoothly blended across the cell. Squashing it (×7 across, ×0.35 up)
makes streaks 20× taller than wide, and scrolling it down (+9t) makes them fall. They only show where the beam is, like real rain.

**Worked example.** p = 2.2: N·V = 0.9 → **0.79** (bright middle); 0.5 → **0.22**; 0.2 → **0.03** (the edge melts away).

### Formula 9: does the storm stay fair? (simulation)

The game's Core classes ran in a console simulation with the same physics (current, crab, lightning, thunder):
6 ships × 20–60 rock fields per night, 240 s each. ±2–3% is noise.

| Keeper | Storm | Night 3 | Night 5 | Night 7 | Night 9 |
|---|---|---|---|---|---|
| Lights every rock | off | 100% docked | 99.7% | 98.9% | 99.4% |
| Lights every rock | **on** | 96.7% | 98.6% | 95.8% | 93.9% |
| Lit half the time | off | 95.0% | 92.5% | 86.1% | 86.4% |
| Lit half the time | **on** | 96.7% | 87.5% | 88.1% | 87.8% |
| Lit half the time | on, **no crab steering** | 95.0% | 87.8% | 83.9% | 86.1% |
| Lit a third of the time | on | 89.2% | 80.0% | 71.7% | 77.5% |
| Never lit | on | **0%** (75% wrecked) | 0% (84%) | 0% (84%) | 0% (84%) |

What it says: a perfect keeper still saves about 94–99% of ships, so the storm stays fair. Lightning alone never saves a ship
(dark: 0%), so the beam stays the core skill. Without the beam, the current turns "frozen" into "wrecked", from 14% on calm
night 1 to 75–89% in the storm. Crab steering is worth a few percent to an imperfect keeper.

---

## 4. Test it ✅

- [ ] Console: no errors, and no pink beam (pink = the shader didn't compile, see errors below).
- [ ] Night Watch, night 1: the beam now has **soft sides** and slowly drifting **mist**; rain streaks sparkle **inside the beam only**.
- [ ] The HUD shows the weather pill (*Light rain*). The night-start toast mentions the current or lightning when there is one.
- [ ] **Test: start night 4**: rain is heavier and slanted, the sea is rougher, and the pill says *current … → E/W · lightning*.
- [ ] Ships visibly **crab**: bows angled into the current while they travel straight. Leave one dark until it freezes: it **drifts**.
- [ ] **Test: lightning strike now**: a branching bolt over the northern sea, the sky and moon flash (2–4 flickers), the pill flashes white,
      rocks near ships **glint** (captains saw them), and a few seconds later the camera shakes and panic markers jump.
- [ ] Count the seconds between flash and shake: about 3 per km (1.5–8.7 s).
- [ ] Shop open (paused): no strikes, no drift. Close it: the storm continues.
- [ ] LEVELS → Level 1 (day): calm sea, no current, no lightning, the beam still looks good.
- [ ] Visual checklist: the bolt and flash are cold blue-white (`lightning`), warm light still comes only from lamps; bloom on the bolt,
      not on the sea; frame time within budget with full rain (night 5+).

## 5. Common errors and fixes 🛠

| Symptom | Cause | Fix |
|---|---|---|
| Beam is pink | `BeamVolume.shader` failed to compile or wasn't copied | Run the copy script; check the Console for the shader error; re-run the M7 menu |
| M7 menu says the shaders are missing | Unity hasn't imported `Assets/Shaders` yet | Click into Unity, wait for the import, run it again |
| No storm at all, night 4 looks calm | The Storm object is missing (you re-ran the **Level 2** menu after M7) | Run **M7 · The Storm** again (it includes Level 2) |
| Lightning flashes but no bolt is visible | It struck far to the side, above the view | Normal; most bolts are visible. Use *Test: lightning strike now* a few times |
| Sky stays bright after leaving Play mode | The flash colours were left on the sky material | `TimeOfDay` re-applies on enable; toggle its mode once, or re-enter Play |
| Ships spin or crab wildly | The current was raised by hand in the Inspector | Keep the current well below ship speed (≤ 0.45 m/s vs 1.2–3 m/s) |
| Rain doesn't slant | Rain isn't the M1 "Rain" root object, so StormDirector has no reference | Re-run M1, then M7 |
| Frame rate drops at night 5+ | 1400 rain particles on a slow GPU | Lower `RainRate` in `StormPlan` (M8 adds a Graphics: Low setting) |
