# M1: The Bay at Night

**Goal:** a moody night bay. A striped lighthouse on a rocky island, a glossy dark sea fading into fog, rain, and a warm
beam you can **aim with the mouse (or A/D)** and **focus with the scroll wheel (or W/S)**. Narrow beams reach far;
wide ones stay close.

**Time:** about 1.5 hours. **Prerequisites:** Unity 6000.6.10f1 with Web Build Support (✅ already installed on your PC).

---

## 1. Create the project (Unity Hub)

**Projects → New project**:

| Field | Value |
|---|---|
| Editor version | **6000.6.10f1** |
| Template | **3D URP** (Hub may call it "Universal 3D") ⚠️ *not* "Get Started" and *not* "Universal 2D" |
| Project name | **`Lighthouse`** |
| Location | **`C:\Dev`** (outside OneDrive) |
| Connect to Unity Cloud / Version Control | ⬜ off |

Click **Create project**. Check: `C:\Dev\Lighthouse` now contains `Assets`, `Packages` and `ProjectSettings`.

## 2. One-time project settings

| Where | Setting | Value | Why |
|---|---|---|---|
| **File → Build Profiles** | Either click **Web** under *Platforms* → **Switch Platform**, **or**, if the **Platform Browser** opens (Unity 6.3+): select **Web**, tick **Desktop – Development**, name it `Web Dev` → **Add Build Profile**, then select it → **Switch Profile** | – | Assets are imported for WebGL from the start. Desktop because we target mouse play in desktop browsers (touch still works). Release profile comes in M10. |
| Edit → Project Settings → **Player** → Other Settings | **Active Input Handling** | `Input System Package (New)` | Our scripts use the Input System. Accept the restart if asked. |
| Window → **Package Manager** → In Project | **Input System** | must be listed (Unity Registry → Install if not) | `Lighthouse.Game` references it |
| Project Settings → **Quality** | note which level has the green ✔ in the **Web** column. In the 3D URP template that's **Mobile** | – | That level's **Render Pipeline Asset** is what the browser uses |
| That **URP asset**: `Assets/Settings/Mobile_RPAsset` | HDR ✅ (default) · **Anti Aliasing (MSAA) 2x** (default: Disabled) · **Render Scale 1** (default: 0.8) · **Main Light Cast Shadows ❌** (default: on) · Additional Lights **Per Pixel**, Per Object Limit **4**, Cast Shadows ❌ (defaults) | – | HDR lets emissive lights bloom; full render scale keeps it crisp on desktop; no shadows keeps WebGL fast |
| That asset's **Renderer**: `Assets/Settings/Mobile_Renderer` | Rendering Path **Forward** · Post-processing ✅ (both already default) | – | Forward is the most compatible path for WebGL |
| Edit → **Preferences → External Tools** | External Script Editor | **Visual Studio Code** → **Regenerate project files** | IntelliSense (you have the Unity extension installed) |
| Preferences → **Colors** | Playmode tint | light red | You'll always see when changes won't be saved |

## 3. Copy the scripts in

Run this from **any** folder (it uses the full path):

```powershell
powershell -ExecutionPolicy Bypass -File "C:\Users\karam\OneDrive\Desktop\web-game\tools\copy-to-unity.ps1" -UnityProject "C:\Dev\Lighthouse\My project (1)"
```

(Your project is at `C:\Dev\Lighthouse\My project (1)` because Hub kept the default name.)

Switch to Unity. It recompiles, and the **Console** must show **no red errors**. You now have:

```
Assets/Scripts/
  Core/  Lighthouse.Core.asmdef   (noEngineReferences: pure C#, unit-testable)
    BeamMath.cs                   ray/plane, bearing, angle smoothing, light budget, inverse square
  Game/  Lighthouse.Game.asmdef   (refs Core + Unity.InputSystem)
    Beam/BeamInput.cs             keyboard/gamepad/mouse/touch → BeamInputFrame
    Beam/LighthouseBeam.cs        aims and focuses the beam; drives the spot light and the cone
    Beam/BeamConeMesh.cs          procedural "light in the rain" cone + fade texture
    Camera/CameraSway.cs          gentle storm sway + trauma shake
  Editor/ Lighthouse.Editor.asmdef (Editor only, never in the web build)
    M1SetupMenu.cs                one-click setup: the "Lighthouse" menu
```

### ⚡ Shortcut: the Lighthouse menu
A **Lighthouse** menu now appears in Unity's top menu bar. **Lighthouse → M1 · Do everything** performs, in about a second:
- the section 2 render settings (MSAA 2x, Render Scale 1, HDR, no shadows) and VS Code as the script editor,
- all section 4 materials (`Assets/Materials`), and
- the whole section 5 scene: renames `SampleScene` to **`Bay`**, sets up the moon, fog, camera, sea, lighthouse,
  lamp head, beam, rain and the post-processing profile (`Assets/Settings/BayVolumeProfile`).

It's safe to run again: it rebuilds `Sea`, `Lighthouse` and `Rain` and resets the materials to the style-guide values.
**Still read sections 4–6.** They explain every value the script sets. Open `M1SetupMenu.cs` to see how each
Inspector click maps to editor API code. You only have to do two things by hand: **Preferences → Colors → Playmode tint**,
and the test in section 7.

> 🎨 Every colour and setting below comes from [visual-style-guide.md](visual-style-guide.md). If you tweak something, update the guide too.

## 4. Materials

In the Project window: `Assets` → right-click → Create → Folder → **`Materials`**. Inside it, right-click →
**Create → Material** for each row. New materials use **Universal Render Pipeline/Lit** by default.

| Material | Shader | Settings |
|---|---|---|
| `M_Sea` | URP/Lit | Base Map colour **`#0A1E2C`**, Metallic 0, **Smoothness 0.85** (glossy highlights where the beam hits) |
| `M_Rock` | URP/Lit | **`#1F232B`**, Smoothness **0.35** (looks wet) |
| `M_TowerWhite` | URP/Lit | **`#E9E4D8`**, Smoothness 0.2 |
| `M_TowerRed` | URP/Lit | **`#B3262E`**, Smoothness 0.25 |
| `M_Roof` | URP/Lit | **`#5E1A1F`**, Smoothness 0.3 |
| `M_LanternGlass` | URP/Lit | Base **`#2A2418`**, **Emission ✅**, Emission colour **`#FFC861`**, **Intensity 2** in the HDR colour picker (intensity is in stops: 2 = ×4) |
| `M_BeamCone` | **URP/Unlit** | **Surface Type Transparent**, **Blending Mode Additive**, **Render Face Both**. Leave Base Map empty: the script assigns a generated fade texture. |

## 5. Build the scene

### 5.1 Scene, environment light and fog
1. Open `Assets/Scenes/SampleScene`, press **F2** and rename it to **`Bay`**.
2. Select **Directional Light** and rename it to **`Moon`**: Rotation **(55, −35, 0)**, Colour **`#7F96D6`**, Intensity **0.12**, Shadow Type **No Shadows**.
3. **Window → Rendering → Lighting → Environment** tab:
   - Skybox Material: **None**
   - Sun Source: **Moon**
   - Environment Lighting → Source **Color**, Ambient Color **`#0F1A2E`**
   - **Other Settings → Fog ✅**: Color **`#0B1526`**, Mode **Exponential Squared**, Density **0.018**
4. Select **Main Camera**:
   - Position **(0, 20, −30)**, Rotation **(32, 0, 0)**, Field of View **50**, Clipping Planes Far **200**
   - Environment → Background Type **Solid Color**, Background **`#0B1526`**. This must equal the fog colour so the horizon disappears.
   - Rendering → **Post Processing ✅**
   - **Add Component → Camera Sway** (keep the defaults)

### 5.2 The sea
1. Hierarchy **+ → 3D Object → Plane**, name it **`Sea`**: Position (0, 0, 0), Scale **(30, 1, 30)** (a plane is 10×10 units, so this is 300×300).
2. Drag **M_Sea** onto it.
3. On its **Mesh Collider**, click ⋮ → **Remove Component**. Ships float with locked height (M2), and a collider here would fight them.

### 5.3 The island and the lighthouse
Hierarchy **+ → Create Empty**, name it **`Lighthouse`**, Position (0, 0, 0). Then right-click `Lighthouse` → **3D Object → …**
for each row (positions and scales are local to `Lighthouse`), and drag on the material:

| Name | Primitive | Position | Scale | Material |
|---|---|---|---|---|
| `Island` | Cylinder | (0, 0.3, 0) | (9, 0.3, 9) | M_Rock |
| `BoulderA` | Sphere | (3.2, 0.5, 2.4) | (2.2, 1.4, 1.8) | M_Rock |
| `BoulderB` | Sphere | (−3.5, 0.4, −1.8) | (1.6, 1.0, 2.0) | M_Rock |
| `Tower` | Cylinder | (0, 4.6, 0) | (1.6, 4, 1.6) | M_TowerWhite |
| `StripeLow` | Cylinder | (0, 2.6, 0) | (1.64, 0.5, 1.64) | M_TowerRed |
| `StripeHigh` | Cylinder | (0, 6.2, 0) | (1.64, 0.5, 1.64) | M_TowerRed |
| `Gallery` | Cylinder | (0, 8.7, 0) | (2.4, 0.1, 2.4) | M_Roof |
| `LanternGlass` | Cylinder | (0, 9.4, 0) | (1.3, 0.6, 1.3) | M_LanternGlass |
| `Roof` | Sphere | (0, 10.15, 0) | (1.5, 0.9, 1.5) | M_Roof |

(A Unity cylinder is 2 units tall, so Scale Y 4 means an 8-unit tower spanning y 0.6 → 8.6.)

### 5.4 The lamp head and the beam
1. Right-click `Lighthouse` → **Create Empty**, name it **`LampHead`**, Position **(0, 9.4, 0)**, Rotation (0, 0, 0). This is the pivot that turns.
2. Right-click `LampHead` → **Light → Spot Light**, name it **`BeamLight`**: Position **(0, 0, 0.7)**, Colour **`#FFE3A3`**,
   Mode **Realtime**, Shadow Type **No Shadows**. (Range, Spot Angle and Intensity are set by the script every frame.)
3. Right-click `LampHead` → **Create Empty**, name it **`BeamCone`**, Position **(0, 0, 0.7)**. Then:
   **Add Component → Mesh Filter**, **Mesh Renderer** (Materials → Element 0 = **M_BeamCone**) and **Beam Cone Mesh**.
4. Select `LampHead` → **Add Component → Lighthouse Beam**, and drag in the references:
   **View Camera** = Main Camera, **Beam Light** = BeamLight, **Beam Cone** = BeamCone. Keep the other defaults.

### 5.5 Rain
1. Hierarchy **+ → Effects → Particle System**, name it **`Rain`**: Position **(0, 22, 12)**, Rotation **(90, 0, 0)** (so it emits downward).
2. Module values:

| Module | Setting |
|---|---|
| Main | Duration 5, Looping ✅, **Prewarm ✅**, Start Lifetime **1.1**, Start Speed **22**, Start Size **0.06**, Start Color **`#9FB6D6`** alpha 110, Simulation Space **World**, Max Particles **1500** |
| Emission | Rate over Time **1000** |
| Shape | Shape **Box**, Scale **(70, 60, 1)** |
| Velocity over Lifetime | ✅ Space **World**, Linear X **−4** (wind) |
| Renderer | Render Mode **Stretched Billboard**, Speed Scale **0.02**, Length Scale **3** |

### 5.6 Post-processing (the "Stormlight" grade)
Select **Global Volume**. If there isn't one: Hierarchy **+ → Volume → Global Volume**, then click **New** next to Profile.
Remove any overrides not listed (⋮ → Remove), then **Add Override** and tick each property you change:

| Override | Values |
|---|---|
| Bloom | Threshold **1.0**, Intensity **0.9**, Scatter **0.7**, High Quality Filtering ❌ |
| Tonemapping | Mode **Neutral** |
| Vignette | Intensity **0.35**, Smoothness **0.5** |
| Color Adjustments | Post Exposure **0.2**, Contrast **12**, Saturation **−5** |
| White Balance | Temperature **−10** |
| Film Grain | Type **Thin1**, Intensity **0.2** |

**Ctrl+S** to save the scene.

---

## 6. The maths, with numbers

Conventions: the sea is y = 0, the lamp is at height **h = 9.4**, and bearings are degrees clockwise from north (+Z).

### Formula 1: where is the mouse pointing on the sea? (ray–plane intersection)

**Math.** The camera ray is p(t) = o + t·d. The sea is the plane y = 0. Solve o_y + t·d_y = 0:

```
t = (0 − o_y) / d_y          (valid if d_y ≠ 0 and t > 0)
hit = (o_x + t·d_x, 0, o_z + t·d_z)
```

**Code** (`BeamMath.TryIntersectHorizontalPlane`)

```csharp
float t = (planeY - oy) / dy;
if (t <= 0f) return false;          // sea is behind the camera
hitX = ox + t * dx;  hitZ = oz + t * dz;
```

**Worked example.** Camera o = (0, 20, −30); the mouse ray d = (0.30, −0.45, 0.84).
t = −20 / −0.45 = **44.44**, so hit = (0 + 44.44·0.30, 0, −30 + 44.44·0.84) = **(13.33, 0, 7.33)**.
(d doesn't need to be normalized: t simply scales to match.)

### Formula 2: which way is that from the tower? (bearing)

**Math**

```
bearing = atan2(Δx, Δz)      ← x first! 0° = north (+Z), 90° = east (+X)
```

**Code**

```csharp
public static float BearingDeg(float dx, float dz) => (float)Math.Atan2(dx, dz) * Rad2Deg;
```

**Worked example.** Tower at the origin, hit (13.33, 7.33): atan2(13.33, 7.33) = **61.2°** (east-north-east).
The classic bug `atan2(dz, dx)` gives 28.8°, which mirrors the beam across the diagonal.

### Formula 3: turning smoothly, the short way round

**Math.** Shortest signed difference, then move a fixed *fraction* per frame:

```
Δ = ((target − current) mod 360) wrapped into (−180, 180]
k = 1 − e^(−s·Δt)
current ← current + k·Δ
```

**Code**

```csharp
float d = (toDeg - fromDeg) % 360f;  if (d > 180f) d -= 360f; else if (d <= -180f) d += 360f;
float k = 1f - (float)Math.Exp(-sharpness * dt);
return currentDeg + DeltaAngle(currentDeg, targetDeg) * k;
```

**Worked example.** current = 350°, target = 10°: (10 − 350) mod 360 = −340, wrapped to **+20°** (not −340°!).
With s = 8 at 60 fps (Δt = 0.0167): k = 1 − e^(−0.133) = **0.125**, so the next angle is 350 + 2.5 = **352.5°**.
The remaining error shrinks as e^(−8t), so 95% is covered after ln(20)/8 = **0.37 s**. That's the "heavy but responsive" feel.
Because of the `exp`, it feels identical at 30, 60 or 144 fps.

*Keys:* holding A/D keeps the target a constant lead L = speed / s ahead, so the beam turns at ≈ s·L = **90°/s**.

### Formula 4: the light budget (narrow and far vs wide and near)

**Math.** The lit area on the sea is a circular sector. With angle θ (radians) and radius R its area is
A = ½·θ·R². Keeping A constant:

```
R = √(2A / θ)
```

**Code**

```csharp
float theta = Math.Max(spreadDeg, 1f) * Deg2Rad;
return (float)Math.Sqrt(2f * lightBudget / theta);
```

**Worked example.** A = 280 u²:

| Spread | θ (rad) | Reach R |
|---|---|---|
| 20° | 0.349 | **40.1** |
| 40° | 0.698 | **28.3** |
| 70° | 1.222 | **21.4** |

Halving the angle multiplies the reach by √2 ≈ 1.41. This trade-off is the core decision you'll make every few seconds once ships arrive.

### Formula 5: keeping the far end bright (inverse-square law) and tilting the beam

**Math.** Light from a point fades with distance squared, E = I / d². The far end of the beam is at slant distance
d = √(R² + h²), so for brightness E there we need **I = E·(R² + h²)**. To land the light's centre at horizontal
distance x, tilt it down by **pitch = atan(h / x)**.

**Code**

```csharp
beamLight.intensity = endBrightness * (Reach * Reach + h * h);
float lightPitch = BeamMath.PitchToHit(h, Reach * lightAimFraction);  // atan2(h, x)
```

**Worked example.** h = 9.4, spread 40° → R = 28.3:
- d² = 28.3² + 9.4² = 802 + 88 = **890**, so I = 0.5 · 890 = **445**.
- Light pitch: x = 0.65 · 28.3 = 18.4, so atan(9.4 / 18.4) = **27.0°** down.
- Cone pitch: atan(9.4 / 28.3) = **18.4°**. Cone length √890 = **29.8**, radius 29.8 · tan 20° = **10.9** (and 3.8 tall after the 0.35 flatten).
- Narrow to 20° (R = 40.1): d² = 1693, so I = **846**. That's twice as bright at the source to look equally bright twice as far away.

### Formula 6 (bonus): how thick is the fog? (exponential squared)

**Math.** Unity's Exponential Squared fog keeps a fraction f of an object's colour at distance d from the camera:

```
f = e^(−(density · d)²)
```

**Code:** nothing to write, because the URP shader does it. We only choose `density` (Lighting → Fog).

**Worked example.** density = 0.018:
- Lighthouse, d ≈ √(20² + 30²) = 36: f = e^(−0.42) = **0.66**, so it's clearly visible.
- Ship spawn about 45 north of the tower, d ≈ 80: f = e^(−2.07) = **0.13**, so only lanterns poke through. That's what we want.
- With density 0.03, the lighthouse itself would be only f = 0.31 visible. That's why we start at 0.018 and raise it slowly each night.

---

## 7. Test it ✅

Press **Play** and **click inside the Game view** once so it gets keyboard focus.

- [ ] Console: **no red errors**.
- [ ] **Move the mouse over the sea**: the beam swings to follow it with a smooth, slightly heavy motion and always turns the short way (try crossing behind the tower).
- [ ] **A / D** (or ←/→) turn the beam at about 90°/s. Moving the mouse again hands control back to it.
- [ ] **Scroll up / W**: the beam narrows and reaches further. **Scroll down / S**: it widens and gets shorter (20° → 40 units, 70° → 21 units).
- [ ] The lit patch on the sea stays similarly bright when you narrow the beam, because intensity follows the inverse-square law.
- [ ] Turn on **Gizmos** in the Game view: the **yellow sector** on the water matches the lit area. That's the gameplay area ships will use in M4.
- [ ] Rain streaks drift slightly left; the camera breathes gently.
- [ ] **Visual checklist** ([style guide](visual-style-guide.md#-per-milestone-visual-checklist-run-before-saying-done)):
  - The lantern room **glows** (bloom) and the beam cone is a soft golden haze, not a solid shape.
  - The sea shows glossy highlights where the beam hits, and no horizon line is visible (fog = background).
  - No default grey objects are left, and only warm colours are lights.
- [ ] Game view → **Stats**: FPS stays well above 60 in the editor.

## 8. Common errors and fixes 🛠

| Symptom / message | Cause | Fix |
|---|---|---|
| `The type or namespace name 'InputSystem' does not exist` / asmdef reference `Unity.InputSystem` missing | Input System package not installed | Package Manager → Unity Registry → **Input System** → Install |
| `'UnityEngine' could not be found` **in Core** | A Unity type was used inside `Scripts/Core` | Intended: Core is pure C#. Use `System.Math` and floats there. |
| Beam doesn't react to the mouse | Game view not focused · Active Input Handling still "Old" · `View Camera` empty and the camera isn't tagged MainCamera | Click the Game view · fix Player settings · drag Main Camera into the field |
| Beam points the opposite way or mirrored | Bearing written as `atan2(dz, dx)` | Must be `atan2(dx, dz)` (formula 2) |
| Beam cone invisible | Material not Transparent/Additive · BeamConeMesh missing · Render Face Front only | Fix the `M_BeamCone` settings from section 4 |
| Beam cone is a hard, bright solid shape | Blending Mode is Alpha instead of **Additive**, or Base Alpha too high | Additive; Base Alpha 0.08–0.15 |
| Pink objects | Material uses a non-URP shader | Shader → Universal Render Pipeline/Lit (or /Unlit for the cone) |
| Sea stays black where the beam hits | Additional Lights disabled or Per Object Limit 0 in the URP asset · light Mode Baked | URP asset → Additional Lights **Per Pixel**, limit 4 · Light Mode **Realtime** · raise End Brightness to 1 |
| Whole screen milky or everything glows | Bloom threshold too low · emission too high | Threshold **1.0**; lantern emission Intensity ≈ 2 (stops, = ×4) |
| Visible horizon line or grey band | Camera background ≠ fog colour | Both **`#0B1526`** |
| Everything is foggy grey | Fog density too high | **0.018** (formula 6) |
| No post-processing at all | Camera Post Processing off, or the Renderer's Post-processing off | Tick both (section 2 and 5.1) |
| Rain falls sideways or up | Rain rotation wrong | Rotation **(90, 0, 0)** |
| Scroll scrolls the web page in a browser build | Expected for now | Fixed in M10 (WebGL template captures the wheel) |
| Inspector changes vanished | Made in Play mode | ⋮ → Copy Component during Play → stop → Paste Component Values |

---

**When everything in section 7 passes, tell me "M1 done"** and include a screenshot if you can. Next is
**M2: Ships that Sail**: boat physics, the `ICaptain` → `ShipCommand` architecture, the harbor, lanterns and wakes.
