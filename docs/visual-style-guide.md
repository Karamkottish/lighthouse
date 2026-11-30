# Visual style guide: "Stormlight"

> **Rule 0: visuals are a feature in every milestone, not a polish step at the end.**
> Every milestone ships looking finished for what it contains. No default grey primitives, no white
> unlit boxes. Run the checklist at the bottom before marking any milestone done.

Constraint: **no external or paid assets**. Everything comes from Unity primitives, procedural meshes and
textures generated in C#, URP lights, fog, post-processing, Particle Systems, Trail Renderers and Shader Graph.

---

## 1. Mood

A rain-soaked night painting. Deep blue-black sea and sky blending into fog, one warm golden beam cutting through it,
tiny amber ship lanterns, the red and green harbor lights. The contrast between **cold environment** and **warm light**
is the whole look: if something is warm-coloured, it is light, and light means safety.

Readability rule: in a half-second glance the player must see (1) where the beam points, (2) every ship's lantern,
(3) which ships are panicking (red pulse) and (4) the harbor.

## 2. Palette (single source of truth)

Defined in code later as `StormPalette` (M6). Never hand-type a different shade.

| Token | Hex | Use |
|---|---|---|
| `sky.fog` | `#0B1526` | Camera background **and** fog colour (they must match so the horizon disappears) |
| `ambient` | `#0F1A2E` | Environment ambient colour |
| `moon` | `#7F96D6` | Directional light, intensity 0.12 |
| `sea.deep` | `#0A1E2C` | Sea base colour |
| `sea.shallow` | `#12394A` | Shallow water near rocks and the island (M7 shader) |
| `sea.foam` | `#CFE8F0` | Foam and wave crests (M7) |
| `rock` | `#1F232B` | Rocks and island (smoothness 0.35, so the beam makes them look wet) |
| `tower.white` | `#E9E4D8` | Lighthouse body |
| `tower.red` | `#B3262E` | Lighthouse stripes |
| `tower.roof` | `#5E1A1F` | Roof, gallery |
| `harbor.stone` | `#2E3440` | Piers, quay, posts |
| `lamp.glow` | `#FFC861` × 4 (HDR picker Intensity 2, since intensity is in stops) | Lantern-room emission |
| `beam.light` | `#FFE3A3` | Beam spot light and cone colour |
| `ship.hull` | `#3A2A20` | Hulls |
| `ship.sail` | `#D8CFC0` | Sails and cabins |
| `ship.lantern` | `#FFB347` × 3 (HDR picker Intensity ≈ 1.6) | Ship lanterns (emissive, no real light) |
| `harbor.port` / `harbor.starboard` | `#FF4D4D` / `#3DFF9A` | Harbor entrance lights (real red/green nautical convention) |
| `buoy.red` / `buoy.green` | `#E23B3B` / `#2FD67E` | Buoys, blinking emission |
| `panic` | `#FF5A36` | Panic pulse ring, danger UI |
| `calm` | `#7FE3FF` | Calm indicator, foghorn ring |
| `ui.panel` | `#0E1624` @ 85% | Panels |
| `ui.border` | `#26364F` | 1 px panel borders |
| `ui.text` / `ui.muted` | `#E8EEF7` / `#8FA0B8` | Text (contrast ratio over 12:1 on the panel colour) |
| `ui.accent` | `#FFC861` | Brass-gold accent: buttons, highlights |
| `ui.success` | `#3DFF9A` | Saved ships |
| `lightning` | `#C9D6FF` (bolt × 6 for bloom; sky flash zenith `#3A4A78`, horizon `#8C9CC8`) | Lightning bolt, flash light, storm pill flash (M7). Cold: it's the storm, not safety |

**Colour-blind safety:** panic is shown by **pulse speed and an icon**, not by red alone. Harbor lights also differ in
**blink pattern** (port: steady, starboard: blinking).

## 3. Lighting, fog and post-processing (URP 3D)

| Item | Setting |
|---|---|
| Rendering path | **Forward** (most compatible with WebGL), HDR ✅ |
| Skybox | None. Camera background Solid Colour `sky.fog` |
| Environment lighting | Source **Colour**, `ambient` |
| Fog | ✅ Exponential Squared, colour `sky.fog`, density **0.018** (night 1: 0.016, +0.002 per night, cap 0.03). See M1 formula 6: at 0.03 the lighthouse itself would be 70% hidden. |
| Moon (Directional) | rotation (55, −35, 0), colour `moon`, intensity **0.12**, shadows off |
| Beam (Spot) | colour `beam.light`, intensity set by script (inverse square, M1 formula 5), shadows off for now |
| Lantern room | URP Lit, Emission ✅ `lamp.glow` × 4 → bloom |
| Volume → Bloom | Threshold **1.0**, Intensity **0.9**, Scatter **0.7**, High Quality Filtering ❌ |
| Volume → Tonemapping | **Neutral** |
| Volume → Vignette | Intensity **0.35**, Smoothness **0.5** |
| Volume → Color Adjustments | Post Exposure **0.2**, Contrast **12**, Saturation **−5** |
| Volume → White Balance | Temperature **−10** (cooler night) |
| Volume → Film Grain | Thin1, Intensity **0.2** (rainy texture) |

Why bloom only hits lights: the threshold is **1.0**, and with HDR only emissive colours multiplied above 1
(lamp ×4, lanterns ×3) cross it. The beam-lit sea stays crisp instead of turning milky.

### 3b. Daylight preset (development mode, for now)

The game is set at night, but while building we work in **daylight** so everything is readable.
`TimeOfDay` (on the `Environment` object) owns both presets; **T** toggles them in Play mode.
The table above is the Night preset. Day:

| Token | Value | Use |
|---|---|---|
| `day.sun` | `#FFF1D6`, intensity 1.4, rotation (35, 150, 0) | Low sun in the north-north-west: glitter runs up the bay towards the camera |
| `day.zenith` / `day.horizon` | `#3D7CC9` / `#C9DCEB` | Sky gradient (`Lighthouse/SkyGradient`) **and** ocean reflection colours |
| `day.fog` | = `day.horizon`, density **0.008** | Far sea melts into the sky |
| `day.ambient` | Trilight `#9CC0E6` / `#B7C6D3` / `#55606B` | Soft sky fill from above, darker from below |
| `day.ocean` | deep `#0B3D5C`, scatter `#1F8A9E`, foam `#F4FAFC` | Water body, light through crests, foam |
| Post-FX | Bloom 1.1 / 0.35, Neutral, Vignette 0.18, Contrast 8, Saturation 10, no grain | `DayVolumeProfile` |

**Rule (both presets): sky horizon colour = fog colour = camera background.** `TimeOfDay` sets all three from one value.
**Ocean:** `Lighthouse/Ocean` shader, 4 Gerstner waves (Σ steepness 0.36), Fresnel sky reflection, crest scatter, sun glint,
crest and shore foam; see [ocean-and-daylight.md](ocean-and-daylight.md).

## 4. Shapes and materials

- **Built from primitives** (lighthouse, harbor, ships) plus **procedural low-poly meshes with flat shading** (rocks, M3).
  Flat-shaded, slightly irregular shapes read clearly at night.
- **Materials:** URP Lit for everything the beam should light (sea, rocks, hulls, tower). Smoothness
  is the key: sea 0.85 (glossy highlights where the beam hits), rocks 0.35 (wet), tower 0.2, hulls 0.3.
- **The beam is two things:** a real **spot light** (lights the sea and rocks) and a **fake volumetric cone**
  (additive transparent mesh with a soft falloff texture, M1; since M7 the hand-written `Lighthouse/BeamVolume` shader:
  soft |N·V| edges, drifting mist, rain streaks only inside the light).
- **Scale:** 1 unit ≈ 1 m. Tower about 10 m, ships 2–3 m long, bay radius about 50 m.

## 5. Motion ("juice") plan

| Effect | Tool | Lands in |
|---|---|---|
| Camera breathes and sways gently in the storm | `CameraSway` (Perlin noise) | M1 |
| Beam swings with weight (exponential smoothing) | `LighthouseBeam` | M1 |
| Rain streaks drifting with the wind | Particle System, stretched billboards | M1 |
| Ships bob and roll (visual child only) | sine offsets per ship | M2 |
| Wake trail behind ships | Trail Renderer, `sea.foam` @ 30% | M2 |
| Harbor lights blink (port steady, starboard blinking) | emission animation | M2 |
| Wreck: tilt, sink, debris and bubbles, lantern flickers out | coroutine + particles | M3 |
| Buoy blink and bob | emission + sine | M3 |
| Lit rocks get a brief "noticed" glint for captains | small emissive flash | M4 |
| Panic ring pulse above ships (speed ∝ panic) | sprite billboard ring | M5 |
| "Saved" sparkle and floating +$ at the harbor; pills pop; toasts slide in | `JuiceDirector` particles + UI transitions | M9 ✅ |
| Animated water: waves, fresnel, foam | hand-written `Lighthouse/Ocean` (Gerstner) | M2½ ✅ (rougher each storm night, M7) |
| Lightning: fractal bolt, sky + moon flash, delayed thunder shake | `LightningBoltView` + `TimeOfDay.SetFlash` + `CameraSway.AddTrauma` | M7 ✅ |
| Rain slants with the wind; mist drifts in the beam | particle velocity + global `_StormWind` | M7 ✅ |
| Foghorn: expanding `calm` ring riding the waves; calmed markers flash cyan | LineRenderer on `OceanSurface.HeightAt` + `Lighthouse/Glow` | M8 ✅ |

Easing: smooth-step or ease-out. UI pops take 0.15–0.35 s. The world moves slowly; the UI responds quickly.

## 6. UI style (uGUI + TextMeshPro): "keeper's logbook"

- Font: TextMeshPro's built-in **LiberationSans SDF**. Titles in small caps with letter-spacing +6. Numbers use a monospaced layout.
- Panels: `ui.panel` with a 1 px `ui.border` and a thin `ui.accent` top rule (brass trim). 12 px padding.
- HUD: night and time-to-dawn top-centre; hull tokens (small lighthouse icons) top-left; score top-right;
  Captain's View panel bottom-right (collapsible); touch controls bottom corners on touch devices only.
- Panel scale: `ResponsiveLayout` (since the phone pass): breakpoints **sm < 640 · md < 1024 · lg < 1600 · xl** logical px; touch targets ≥ 44 px
  on sm/md; safe-area insets on every document; xl keeps the 1920×1080 design. Highlight colour for tutorials: brass `ui.accent` ring,
  card top rule `calm`.

## 7. WebGL performance budget

| Item | Budget |
|---|---|
| Frame time | 16.6 ms on a mid-range laptop in Chrome |
| Real-time lights | ≤ 4 (beam, moon, 2 harbor lights); per-object limit 4 |
| Shadows | none until M7 evaluation (max 1 shadowed spot) |
| Triangles on screen | ≤ 80k |
| Rain particles | ≤ 1500 |
| Draw calls / SetPass | ≤ 150 (SRP Batcher on; share materials) |
| Procedural textures | ≤ 256×256 each |

A **Graphics: High / Low** setting (M8 ✅, MENU → Graphics) turns off film grain, reduces rain to 500, disables bloom and simplifies the
water and beam shaders (global keyword `LIGHTHOUSE_LOW_QUALITY`). Phones start on Low.

---

## ✅ Per-milestone visual checklist (run before saying "done")

- [ ] Every new object uses a palette material. No default grey or white primitives are left.
- [ ] Warm = light, cold = environment. Nothing warm-coloured that isn't a light source.
- [ ] Fog hides the far edge of the world; the background colour equals the fog colour (no visible horizon line).
- [ ] Bloom only on emissive lights (lamp, lanterns, harbor/buoy lights). The sea is not milky.
- [ ] At least one motion cue from section 5 for anything new the player interacts with.
- [ ] Readable at 1280×720 and in a phone-sized window.
- [ ] Frame time is still within budget (check the Stats overlay in the Game view).
