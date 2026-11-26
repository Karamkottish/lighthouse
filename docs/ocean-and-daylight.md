# Ocean and Daylight (a side milestone between M2 and M3)

**Goal:** replace the flat glossy plane with a **real wavy ocean**: rolling swell, sharp crests with foam, turquoise light
glowing through the wave tops, sun glitter, sky reflections that grow stronger towards the horizon, and foam rings around the
island. Ships **ride the actual waves**: they rise, pitch and roll with the water under them. And, **for now**, the bay is in
**daylight** with a blue sky, so it's easier to see what you're building. Night returns with one click (or **T** in Play mode).

**New concepts:** writing a URP shader by hand (HLSL), vertex displacement, procedural meshes, keeping CPU and GPU maths in
sync, Fresnel reflection, `[ExecuteAlways]`, and environment presets.

---

## 1. What's new

```text
Assets/Shaders/Ocean.shader          Gerstner waves on the GPU + water shading (no textures)
Assets/Shaders/SkyGradient.shader    sky gradient + sun disk; horizon colour = fog colour
Core/OceanMath.cs                    the SAME wave maths in plain C#: ships ask "how high is the water here?"
Game/Ocean/OceanSurface.cs           builds the ocean mesh, sends waves to the shader, answers HeightAt(x, z)
Game/Environment/TimeOfDay.cs        Day / Night presets: sun, sky, ambient, fog, post-FX, rain, ocean colours
Game/Ships/ShipBob.cs                (upgraded) hull samples the waves at bow, stern, port and starboard
Editor/OceanSetupMenu.cs             the one-click setup
```

```text
              ┌────────── OceanSurface (C#) ──────────┐
 wave settings│  sends _WaveA…D + _OceanTime ─────────┼──► Ocean.shader (GPU): moves 33k vertices every frame
              │  OceanMath.HeightAt(x, z, t) ◄────────┼─── ShipBob: "how high is the water under my bow?"
              └────────────────────────────────────────┘
          same formulas, same clock → ships float on exactly the waves you see
```

## 2. Do it

1. Copy the files (the copy script now also copies `Assets/Shaders`):
   ```powershell
   powershell -ExecutionPolicy Bypass -File "C:\Users\karam\OneDrive\Desktop\web-game\tools\copy-to-unity.ps1" -UnityProject "C:\Dev\Lighthouse\My project (1)"
   ```
2. Click into Unity and wait for the compile. **Shaders compile too.** If the Console shows `Shader error in 'Lighthouse/Ocean'`, send me the line.
3. **Lighthouse → Ocean + Daylight (waves, sky, day lighting)**. It:
   - creates `M_Ocean` and `M_Sky`, replaces the `Sea` plane with an **`Ocean`** object (OceanSurface),
   - creates `Assets/Settings/DayVolumeProfile` (softer bloom, no film grain, a touch more saturation),
   - adds an **`Environment`** object with **TimeOfDay = Day**, linked to the sun, volume, rain, ocean and sky,
   - reframes the camera to **(0, 20, −36), pitch 22°**, so a band of sky shows above the sea,
   - switches the editor to the **Mobile** quality level, so what you see in the editor is what the web build renders,
   - rebuilds the `Ship` prefab, with the wake now under `Visual` so it rides the waves with the hull.
4. Press **Play**. Press **T** to flip between Day and Night, or change **Mode** on `Environment` in edit mode.
5. Optional: Scene view → toggle **Always Refresh** (the "effects" dropdown) to see the waves move in edit mode.

## 3. Ocean settings you can play with (`Ocean` → Ocean Surface)

| Setting | Default | Try |
|---|---|---|
| Waves[0..3] bearing / wavelength / steepness | 200° 16 0.12 · 235° 10 0.10 · 170° 6 0.08 · 255° 3.5 0.06 | Sum of steepness ≤ 1 (formula 3) |
| Wave Scale | 1 | 0 = mirror-flat bay, 1.8 = storm (M7) |
| Cells | 180 | 120 for weak laptops (fewer vertices) |
| Shore radius / width | 4.6 / 1.6 | Matches the island's edge |

On the material (`M_Ocean`): Sun Glint Sharpness/Strength, Ripple Strength, Crest Scatter, Crest Foam.
The colours are set by TimeOfDay, so change them in its Day/Night presets.

## 4. The Day preset (palette added to the style guide)

| Item | Day | Night |
|---|---|---|
| Sun / moon | `#FFF1D6`, 1.4, rotation (35, 150, 0): low sun in the north-north-west, so glitter sparkles up the bay | `#7F96D6`, 0.12, (55, −35, 0) |
| Sky zenith / horizon (= fog) | `#3D7CC9` / `#C9DCEB` | `#070D1A` / `#0B1526` |
| Ambient | Trilight `#9CC0E6` / `#B7C6D3` / `#55606B` | Flat `#0F1A2E` |
| Fog density | 0.008 | 0.018 |
| Ocean deep / scatter / foam | `#0B3D5C` / `#1F8A9E` / `#F4FAFC` | `#06121C` / `#0E3442` / `#9FB6C4` |
| Post-FX | DayVolumeProfile | BayVolumeProfile (the Stormlight grade) |
| Rain | off | on |

---

## 5. The maths, with numbers

### Formula 1: a Gerstner wave (why crests are sharp and troughs are round)

A flat sine wave only moves points up and down, which looks like rubber. Real water particles move in **circles**, so they
bunch together under crests and spread out in troughs. Gerstner waves model exactly that.

**Math.** For a point resting at p = (x, z) on a flat sea, with direction D (unit), wavelength L and steepness s:

```text
k = 2π / L          c = √(g / k)          a = s / k
f = k · (D·p − c·t)
offset = ( Dx · a · cos f ,   a · sin f ,   Dz · a · cos f )
```

**Code** (identical in `OceanMath.Displacement` and the shader's `GerstnerWave`)

```csharp
float f = k * (w.DirX * x + w.DirZ * z - w.Speed * t);
dx += w.DirX * a * cos;   dy += a * (float)Math.Sin(f);   dz += w.DirZ * a * cos;
```

**Worked example.** Main swell: L = 16, s = 0.12, travelling towards bearing 200° (D = (−0.342, −0.940)).
k = 2π/16 = **0.393**, a = 0.12/0.393 = **0.306 u** (a 61 cm crest-to-trough swell).
At p = (0, 0), t = 0: f = 0, so offset = (−0.342·0.306, 0, −0.940·0.306) = **(−0.105, 0, −0.287)**.
The point is pushed forward horizontally at water level. A quarter period later (t = 0.8 s) it's at **(0, −0.306, 0)**, the
bottom of its circle. Each water point traces a circle of radius 0.306.

### Formula 2: dispersion (long waves are fast)

**Math.** In deep water, ω² = g·k, so the phase speed c = ω/k = **√(g/k) = √(g·L / 2π)**.

| Wave | L | c (u/s) | Period T = L/c |
|---|---|---|---|
| A (swell) | 16 | **5.00** | 3.20 s |
| B | 10 | 3.95 | 2.53 s |
| C | 6 | 3.06 | 1.96 s |
| D (chop) | 3.5 | **2.34** | 1.50 s |

Because each wave has its own speed, the four never line up the same way twice. That's why the sea never looks
like a repeating loop. This is real physics, not a tuning value.

### Formula 3: the steepness budget

**Math.** At a crest, points move sideways by Σ sᵢ times their spacing. If **Σ s > 1**, points overtake each other and the surface
folds into loops. Ours: 0.12 + 0.10 + 0.08 + 0.06 = **0.36** (calm bay). The storm in M7 multiplies by up to 1.8 (0.65), still safe.
The largest possible crest is Σ a = **0.575 u** above the mean, which is why the island's top (y = 0.6) only occasionally gets washed.

### Formula 4: exact normals from derivatives

**Math.** Differentiate the displacement along x and z to get the surface's tangent T and binormal B, then **N = normalize(B × T)**.
For one wave: T += (−Dx²·s·sin f, Dx·s·cos f, −Dx·Dz·s·sin f), B += (−Dx·Dz·s·sin f, Dz·s·cos f, −Dz²·s·sin f).

**Check.** A flat sea gives T = (1, 0, 0) and B = (0, 0, 1), and B × T = (0, 1, 0): straight up. ✓
The shader recomputes this **per pixel**, so highlights stay crisp even where mesh cells are 4–6 units wide.

### Formula 5: Fresnel (why distant water is a mirror)

**Math.** Schlick's approximation for water (F0 = 0.02): **F = F0 + (1 − F0)(1 − cos θ)⁵**, where θ is the angle between the
view ray and the surface normal. F is the fraction reflected (sky); 1 − F shows the water body.

| View angle from vertical | 0° | 60° | 73° | 80° | 85° |
|---|---|---|---|---|---|
| F | 0.02 | 0.05 | 0.19 | **0.40** | **0.64** |

Looking straight down you see into the water; near the horizon the sea mirrors the sky. That gradient is a large part of why
it reads as real. The camera's centre ray hits the sea at about 68° from vertical (F ≈ 0.11), and the far bay is above 80°.

### Formula 6: "how high is the water here?" (inverting the displacement)

Gerstner moves points **sideways**, so the water above world position (x, z) actually came from a different rest point.

**Math.** Fixed-point iteration: start with p₀ = target, then repeat **pₙ₊₁ = target − offsetₓz(pₙ)**, and read the height at the final p.

**Code** (`OceanMath.HeightAt`, 3 iterations)

```csharp
for (int i = 0; i < iterations; i++) { Displacement(..., px, pz, t, out ox, out _, out oz); px = x - ox; pz = z - oz; }
```

**Worked example** (all 4 waves, target (3, 5), t = 2 s). Distance between where the guess lands and the target:

| Iteration | 0 | 1 | 2 | 3 |
|---|---|---|---|---|
| Error | 0.239 | 0.0174 | 0.0012 | **0.0001** |

Height −0.026 (naive) vs **−0.047** (correct). The error shrinks about 14× per iteration because the steepness sum (0.36) is well below 1.

### Formula 7: floating a ship

**Math.** Sample the water at bow, stern, port and starboard. Height = mean − draft, **pitch = atan2(h_stern − h_bow, L)**,
**roll = atan2(h_port − h_starboard, beam)**. Then smooth with k = 1 − e^(−5·Δt), so a heavy hull lags the water slightly.

**Worked example.** Ship at (0, 10) heading north, t = 2 s: bow −0.342, stern −0.406, so pitch = atan2(−0.064, 2.2) = **−1.67°**
(bow slightly up as the swell lifts it). Signs: +X rotation = nose down and +Z = starboard down, hence the argument order.

### Formula 8: a mesh that's dense where you look

**Math.** Map evenly spaced s ∈ [−1, 1] through **W·(a·s + (1 − a)·s³)**, with a = 0.35. Slope at the centre: W·a; at the edge: W·(a + 3(1 − a)).

**Worked example.** 180 cells, W = 150 (x): cells are **0.58 u** near the lighthouse and **3.8 u** at the edges.
In z the near side (80 u) gets **0.31 u** cells right under the camera and the far side (250 u) **6.3 u** in the haze.
That's 181² = **32,761 vertices / 64,800 triangles**, inside the 80k-triangle WebGL budget, with detail exactly where the camera looks.

### Bonus: why the camera moved

The vertical FOV is 50°, so the view spans pitch ± 25°. At the old pitch of 32° the top of the screen looked 7° **below** the horizon,
so no sky was visible. At **22°** the top edge looks **3° above** it (a band of sky) and the bottom edge (47° down from 20 u high)
still reaches z ≈ −17, so the harbor stays in frame.

---

## 6. Test it ✅

- [ ] No `Shader error` lines in the Console; `Ocean` isn't pink.
- [ ] A **blue sky** with a soft sun glow at the top of the screen; the far sea fades into pale haze with **no visible seam**.
- [ ] The sea **rolls**: long swells travel south-west towards the harbor, with smaller chop on top; crests are sharper than troughs.
- [ ] **Turquoise** light glows through crests when you look towards the sun; **white foam** flecks on the highest crests.
- [ ] **Sun glitter** sparkles up the bay; distant water mirrors the sky more than near water (Fresnel).
- [ ] **Foam rings** pulse around the island.
- [ ] Ships **rise, pitch and roll with the swell**, sitting slightly *in* the water, not on top of it; the wake follows the hull.
- [ ] Press **T** in Play mode: night returns with moon, fog, rain and the dark Stormlight grade; the **beam now lights the waves**.
- [ ] Stats: FPS still well above 60 in the editor.

## 7. Common errors and fixes 🛠

| Symptom | Cause | Fix |
|---|---|---|
| Ocean is pink | Shader failed to compile | Console → the `Shader error in 'Lighthouse/Ocean'` line → send it to me |
| Ocean invisible | Viewed from below, or mesh missing | It faces up; select `Ocean`, disable and re-enable OceanSurface |
| Ships float above or sink below the waves | Wrong `_OceanTime`, or two oceans in the scene | Only one `Ocean`; don't edit `_OceanTime` by hand |
| Waves don't move in the Scene view | Edit-mode refresh | Scene view → effects dropdown → Always Refresh |
| A hard line where the sea meets the sky | Fog colour ≠ sky horizon | TimeOfDay sets both from one value; don't change fog by hand |
| Waves fold over into spiky loops | Σ steepness × Wave Scale > 1 | Lower the steepness or Wave Scale |
| Everything still looks like night | Environment Mode is Night, or TimeOfDay missing | Set Mode = Day, or re-run the menu |
| The beam doesn't light the water | Additional lights disabled in the URP asset | Mobile_RPAsset → Additional Lights: Per Pixel |
| Low FPS on a laptop | Too many vertices | OceanSurface → Cells 120 |

---

When it looks good, carry on with M2's checklist (ships, harbor, wakes) and tell me **"M2 done"**. Then **M3** adds rocks,
with foam around them using the same shoreline trick.
