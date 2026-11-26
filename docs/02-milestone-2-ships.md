# M2: Ships that Sail

**Goal:** wooden sailing ships with glowing lanterns emerge from the fog in the north, sail around the west side of the
island, pass between the harbor's **red** and **green** lights, and dock. They bob on the swell, lean out of turns and
leave a fading wake. Your beam already lights them up as they pass, a preview of M4.

**New concepts:** Rigidbody in 3D (constraints, damping, angular velocity in radians), **prefabs**, **trigger colliders**,
**C# events**, **coroutines**, and the `ICaptain → ShipCommand` architecture.

**Time:** about 1–1.5 hours (or 5 minutes with the menu shortcut, then read on).

---

## 1. Architecture: who steers?

```text
                  every 0.1 s                         every physics step (50 Hz)
 ICaptain ── Decide(CaptainContext) ──► ShipCommand ──► ShipController ──► Rigidbody forces
 (WaypointCaptain now,                 (rudder, throttle)    (thrust, rudder, keel)
  AI captain in M5)
```

- **`ShipCommand`** (Core): rudder −1…+1 (port…starboard), throttle 0…1. Clamped in the constructor.
- **`ICaptain`** (Core): `ShipCommand Decide(in CaptainContext c)`. The context holds time, position, heading and speed;
  M4 will add "what do I see".
- **`WaypointCaptain`** (Core): a *blind* test captain that follows the harbor route. It's pure C#, so it's unit-testable.
- **`ShipController`** (Game): turns commands into physics. It never knows which captain it has.
- **`HarborMouth`** (Game): a trigger volume plus the route. Calls `ship.Dock()` and raises an event.

Same idea as M1: decisions in pure C#, Unity only for physics and drawing.

## 2. Copy the new scripts

```powershell
powershell -ExecutionPolicy Bypass -File "C:\Users\karam\OneDrive\Desktop\web-game\tools\copy-to-unity.ps1" -UnityProject "C:\Dev\Lighthouse\My project (1)"
```

New files:

```text
Core/  ShipCommand.cs  ICaptain.cs (+ CaptainContext)  ShipMath.cs  WaypointCaptain.cs
Game/  Ships/ShipController.cs  Ships/ShipBob.cs  Ships/ShipSpawner.cs
       Harbor/HarborMouth.cs  Harbor/HarborLight.cs
Editor/ SetupUtil.cs (shared helpers)  M2SetupMenu.cs
```

## 3. ⚡ Shortcut

**Lighthouse → M2 · Build ships + harbor** creates the materials, the **`Assets/Prefabs/Ship.prefab`**, the **Harbor**
and the **ShipSpawner** in the Bay scene. It's safe to re-run. Sections 4–5 explain exactly what it builds, so read them anyway.

## 4. Materials (style-guide palette)

| Material | Shader | Settings |
|---|---|---|
| `M_Hull` | URP/Lit | **`#3A2A20`**, Smoothness 0.3 |
| `M_Sail` | URP/Lit | **`#D8CFC0`**, Smoothness 0.15 |
| `M_ShipLantern` | URP/Lit | Base `#3A2A10`, **Emission `#FFB347`, Intensity ≈ 1.6** (×3) |
| `M_Pier` | URP/Lit | **`#2E3440`** (`harbor.stone`), Smoothness 0.3 |
| `M_HarborRed` | URP/Lit | Base `#3A1010`, **Emission `#FF4D4D` ×3** |
| `M_HarborGreen` | URP/Lit | Base `#0F3A24`, **Emission `#3DFF9A` ×3** |
| `M_Wake` | URP/Particles/Unlit | Surface Transparent, Blending Alpha |

## 5. Build it by hand (what the menu does)

### 5.1 The Ship prefab
A **prefab** is a reusable template, like a React component: every ship in the game is an instance of it.

1. Hierarchy **+ → Create Empty**, name it **`Ship`**, at (0, 0, 0).
2. **Add Component → Rigidbody**:

| Field | Value | Why |
|---|---|---|
| Mass | 1 | Tuning values are accelerations anyway |
| **Linear Damping** | **0.5** | Water drag: top speed = 1.5 / 0.5 = **3 u/s** (formula 2) |
| Angular Damping | 0.5 | Overwritten by our rudder code |
| **Use Gravity** | ❌ | The ship floats at y = 0 |
| Interpolate | **Interpolate** | Smooth motion between 50 Hz physics steps |
| Collision Detection | Continuous | |
| **Constraints** | Freeze Position **Y** · Freeze Rotation **X** and **Z** | The body stays flat; bobbing is visual only |

3. **Add Component → Box Collider**: Center (0, 0.35, 0.1), Size (1.1, 0.8, 2.9).
4. Right-click `Ship` → Create Empty → **`Visual`**. Add **Ship Bob**. Under `Visual`, create these primitives,
   then **remove each one's collider** (⋮ → Remove Component), because the root box is the only collider:

| Name | Primitive | Position | Rotation | Scale | Material |
|---|---|---|---|---|---|
| Hull | Cube | (0, 0.25, 0) | – | (1.0, 0.5, 2.2) | M_Hull |
| Bow | Cube | (0, 0.25, 1.1) | (0, **45**, 0) | (0.707, 0.5, 0.707) | M_Hull |
| Cabin | Cube | (0, 0.65, −0.55) | – | (0.7, 0.35, 0.8) | M_Sail |
| Mast | Cylinder | (0, 1.4, 0.35) | – | (0.08, 0.9, 0.08) | M_Hull |
| Sail | Cube | (0, 1.45, 0.05) | – | (0.04, 1.1, 0.6) | M_Sail |
| Lantern | Sphere | (0, 2.38, 0.35) | – | (0.2, 0.2, 0.2) | M_ShipLantern |

   (The bow trick: a square turned 45° pokes out as a point. Half its diagonal is 0.5, matching the hull's half-width.)
5. Right-click `Ship` → Create Empty → **`Wake`**: Position (0, 0.03, −1.2), **Rotation (−90, 0, 0)**.
   **Add Component → Trail Renderer**: Time 2.5, Min Vertex Distance 0.15, **Alignment Transform Z**,
   Width curve 0.5 → 1.6, Colour `#CFE8F0` with alpha 0.35 → 0, Material **M_Wake**, Cast Shadows Off.
   (Transform Z alignment makes the ribbon face the object's +Z, and the −90° X rotation points +Z up, so the ribbon lies flat on the water.)
6. Add **Ship Controller** to `Ship` and drag `Visual` into its **Visual** field. Keep the defaults:
   Thrust 1.5, Max Turn Rate 35, Full Rudder Speed 1.5, Keel Grip 3, Think Interval 0.1.
7. Drag `Ship` into `Assets/Prefabs` to make the prefab, then **delete it from the scene**. The spawner creates ships.

### 5.2 The harbor (south-west of the island)
1. Create Empty **`Harbor`** at **(−12, 0, −14)**. Add **Box Collider**: **Is Trigger ✅**, Center (0, 0.5, 0), Size (5, 2, 3).
2. Children (local positions):

| Name | Primitive | Position | Scale | Material |
|---|---|---|---|---|
| PierWest | Cube | (−3.5, 0.4, −1) | (1, 0.8, 8) | M_Pier |
| PierEast | Cube | (3.5, 0.4, −1) | (1, 0.8, 8) | M_Pier |
| Quay | Cube | (0, 0.4, −5.5) | (8, 0.8, 1) | M_Pier |
| PostWest / PostEast | Cylinder | (∓3.5, 1.2, 3) | (0.25, 0.4, 0.25) | M_Pier |
| LampEast (**red, steady**) | Sphere | (3.5, 1.75, 3) | 0.3 | M_HarborRed |
| LampWest (**green, blinking**) | Sphere | (−3.5, 1.75, 3) | 0.3 | M_HarborGreen |

3. Each lamp gets a child **Point Light** (colour = lamp colour, Range 7, Intensity 6, no shadows) and a **Harbor Light**
   component (Pattern: east *Steady*, west *Blink*; Point Light and Lamp Renderer references; Colour; Emission 3).
   ⚓ Real-world detail: in IALA region A (Europe and most of the world), a ship *entering* harbor keeps **red to port (left)**.
   Our ships enter heading south, so their left is east, which puts red on the east pier.
   The blink pattern also makes the two lights distinguishable for colour-blind players.
4. Route waypoints (empty children): **Route 1 Offing** (−1, 0, 22), **Route 2 Approach** (0, 0, 8), **Route 3 Berth** (0, 0, −3).
   In world space that's (−13, 8) → (−12, −6) → (−12, −17). The offing keeps ships well west of the island.
5. Add **Harbor Mouth** and fill **Route** with the three waypoints in order.

### 5.3 The spawner
Create Empty **`ShipSpawner`** at (0, 0, 0) (the lighthouse). Add **Ship Spawner**: Ship Prefab = `Ship` prefab, Harbor = `Harbor`.
Defaults: Spawn Radius 45, Arc Half Angle 50, Auto Interval 14 s, First Ship Delay 2 s, Max Ships 3.

**Ctrl+S.**

---

## 6. The maths, with numbers

### Formula 1: where ships appear (polar → Cartesian, bearing convention)

**Math.** x = r·sin β, z = r·cos β. (Sine for x, because bearings are measured from north (+Z), clockwise.)

**Code** (`ShipMath.PointOnBearing`)

```csharp
x = centerX + radius * (float)Math.Sin(b);
z = centerZ + radius * (float)Math.Cos(b);
```

**Worked example.** r = 45, β = −30°: x = 45·(−0.5) = **−22.5**, z = 45·0.866 = **38.97**.
Initial heading towards the offing (−13, 8): atan2(−13 + 22.5, 8 − 38.97) = atan2(9.5, −30.97) = **162.9°** (south-south-east).

### Formula 2: sail thrust against water drag

**Math.** dv/dt = a − c·v, so v(t) = (a/c)(1 − e^(−ct)). Top speed is a/c, and the time constant τ = 1/c.

**Code**

```csharp
rb.AddForce(Forward * (command.Throttle * thrust * rb.mass)); // a = thrust; c = Rigidbody Linear Damping
```

**Worked example.** a = 1.5, c = 0.5: top speed **3 u/s**, τ = **2 s**. v(2 s) = 3(1 − e⁻¹) = **1.90**, v(4 s) = **2.59**, v(6 s) = **2.85**.
A car in M1-style physics reached 63% in 1 s; a ship takes 2 s. That heaviness *is* the feel of a ship.

### Formula 3: rudder → yaw rate → turning radius

**Math**

```text
ω = r · ω_max · clamp01(|v| / v_full)        (deg/s; Unity wants rad/s)
R = v / ω_rad
```

**Code**

```csharp
float omegaDeg = ShipMath.TurnRateDeg(command.Rudder, maxTurnRate, v, fullRudderSpeed);
rb.angularVelocity = new Vector3(0f, omegaDeg * Mathf.Deg2Rad, 0f);  // radians! +Y = starboard
```

**Worked example.** ω_max = 35°/s, v_full = 1.5:
- Top speed 3 u/s, full rudder: ω = 35°/s = 0.611 rad/s, so **R = 4.91 u**. A full circle needs about 10 u of sea.
- Slowed to 1.05 u/s: authority 0.7, ω = 24.5°/s = 0.428 rad/s, so **R = 2.46 u**.

That's why captains **slow down to turn** (formula 5) and why rocks seen late are deadly (M4/M5).

> Gotcha: in 3D, `Rigidbody.angularVelocity` is in **radians/second**. Passing 35 instead of 0.61 spins ships like tops.
> And +Y rotation is clockwise seen from above (starboard), so unlike 2D there's no minus sign.

### Formula 4: the keel (sideways drag)

**Math.** v_lat ← v_lat · e^(−g·Δt)

**Code**

```csharp
rb.linearVelocity -= right * (vLat * (1f - ShipMath.KeepFraction(keelGrip, dt)));
```

**Worked example.** g = 3, Δt = 0.02: keep = e^(−0.06) = **0.942** per step, half-life ln2/3 = **0.23 s**.
That's softer than a car tyre, so ships drift visibly through a turn (watch the orange velocity ray separate from the cyan heading ray).

### Formula 5: steering to a waypoint (a proportional controller)

**Math**

```text
Δψ = shortest(heading → bearing to waypoint)          (−180, 180]
rudder = clamp(Δψ / ψ_full, −1, 1)                    ψ_full = 30°
throttle ×= 1 − 0.4·|rudder|                          slow down in turns
```

When the rudder isn't saturated (and v ≥ 1.5): dΔψ/dt = −(ω_max/ψ_full)·Δψ, so the error **decays exponentially**
with τ = ψ_full / ω_max.

**Code**

```csharp
float error = BeamMath.DeltaAngle(headingDeg, desiredDeg);
return Math.Clamp(error / fullRudderAngleDeg, -1f, 1f);
```

**Worked example.** Heading 150°, target 162.9°: Δψ = 12.9°, so rudder = 12.9/30 = **0.43**, and throttle = 1 − 0.4·0.43 = **0.83**.
τ = 30/35 = **0.86 s**, so the error halves every 0.59 s. The captain thinks every 0.1 s, much faster than τ,
so holding a command between thoughts doesn't cause oscillation.
(This is the "P" of the PID controllers you may know from control theory. We don't need I or D here.)

### Formula 6: easing into the berth

**Math.** throttle = clamp(d / d_slow, t_min, 1), with d_slow = 8 and t_min = 0.35.

**Worked example.** d = 12 → **1.0** · d = 4 → **0.5** · d = 2 → **0.35** (the floor, so the rudder still works per formula 3).

### Formula 7: bobbing and leaning (visual only)

**Math**

```text
heave(t) = A·sin(2πft + φ)          A = 0.08, f = 0.35 Hz, φ random per ship
lean     = −k·ω·v                    k = 0.048
```

**Worked example.** One bob every 1/0.35 = **2.9 s**. A full turn at top speed gives lean = −0.048 · 35 · 3 = **−5.0°**
(the port side dips: displacement hulls heel *outward*). The random φ keeps the fleet out of sync.

### Verified by simulation
Before writing this doc I simulated the route with the same Core captain and physics formulas, from 11 spawn
bearings (−50°…+50°). Every ship docked in **19–27 s**, came no closer than **12 u** to the island, and passed the
pier heads with **~3 u** of clearance on each side.

---

## 7. Test it ✅

- [ ] Console: no red errors after the recompile.
- [ ] Press **Play**: after about 2 s a lantern glows in the northern fog. The ship emerges, heads south-south-west, rounds
      the west side of the island, turns into the channel between the **red (steady)** and **green (blinking)** lights,
      slows, docks and shrinks away. The top-left label shows **Docked: 1**.
- [ ] Press **N** (Game view focused): another ship launches (max 3 at sea). A new one also launches every 14 s.
- [ ] Ships **bob out of sync** and **lean outward** in turns. A pale **wake** spreads and fades behind them.
- [ ] Sweep your **beam** across a ship: the hull and sail light up warmly; in the dark only the lantern shows.
- [ ] Gizmos on: **cyan** heading ray, **orange** velocity ray (they separate while drifting); the harbor route shows as green spheres and lines in the Scene view.
- [ ] Ships never tilt physically or rise or sink (the Rigidbody constraints work).
- [ ] **Visual checklist**: every new object uses palette materials, lanterns and harbor lights bloom, hulls are dark
      until lit, the wake is subtle (no bright white ribbon), and FPS is still well above 60.

## 8. Common errors and fixes 🛠

| Symptom | Cause | Fix |
|---|---|---|
| Ships spin like tops | Angular velocity given in degrees | Multiply by `Mathf.Deg2Rad` (formula 3) |
| Ships fall, flip or float upward | Gravity on or constraints missing | Use Gravity ❌; Freeze Position Y, Rotation X and Z |
| Ships never dock | Harbor collider not **Is Trigger**, or the ship has no Rigidbody/Collider | Check both; triggers need a Rigidbody on one side |
| Ships crash into the island | Route order wrong or Offing missing | Route = Offing, Approach, Berth |
| Ships steer away from the target | Bearing as `atan2(dz, dx)` or Right vector sign | `atan2(dx, dz)`; Right = (f.z, 0, −f.x) |
| Wake is a vertical ribbon | Wake rotation or alignment wrong | Rotation (−90, 0, 0), Alignment Transform Z |
| Wake is pink | M_Wake not a URP particle shader | URP/Particles/Unlit, Transparent |
| N does nothing | Game view not focused, or Max Ships reached | Click the Game view; wait for one to dock |
| `MissingReferenceException` after docking | Code kept a reference to a destroyed ship | `ShipSpawner` already removes destroyed ships; check your own code with `if (ship == null)` |
| Changes to the prefab don't show | Edited an instance, not the prefab | Double-click the prefab to open Prefab Mode, or Overrides → Apply All |
| Harbor lights don't glow | Emission keyword off | Material → Emission ✅ (the menu sets it) |

---

**When section 7 passes, tell me "M2 done".** Next: **M3: Rocks, Reefs and Wrecks**. Procedural low-poly rocks from a seed,
collisions that wreck ships (tilt, sink, debris, a lantern flickering out) and blinking buoys. The test captain is blind,
so you'll finally see why the beam matters.
