# 00: Unity crash course for a web developer (3D edition)

## The 10 concepts

| # | Unity | Web analogy | What it means in practice |
|---|---|---|---|
| 1 | **Scene** | A page or route | A saved file (`.unity`, YAML) holding a tree of objects. We use one scene, `Bay`. |
| 2 | **GameObject** | A DOM element | An empty node with a **Transform** (position, rotation, scale in 3D). GameObjects nest in the **Hierarchy** like the DOM; children move with their parent. |
| 3 | **Component** | Mixins or React hooks attached to an element | Behaviour attached to a GameObject: `MeshRenderer` draws, `Light` lights, `Rigidbody` makes it physical, `Collider` gives it a shape. |
| 4 | **Prefab** | A React component | A reusable template. Instances override "props", and editing the prefab updates every instance. Every ship will be an instance of one `Ship` prefab. |
| 5 | **MonoBehaviour** | A component class | Your C# class that *is* a component. Unity calls its lifecycle methods by name. You never `new` it. |
| 6 | **Lifecycle** | Constructor, `componentDidMount`, listeners | `Awake` is constructor-like (cache references). `OnEnable`/`OnDisable` are like `addEventListener`/`removeEventListener`. `Start` runs after every object's `Awake`. `OnDestroy` is unmount. |
| 7 | **Update / FixedUpdate / LateUpdate** | `requestAnimationFrame` vs `setInterval(20)` | `Update` runs once per rendered frame (input, the beam). `FixedUpdate` runs on a fixed **50 Hz** physics clock (ships). `LateUpdate` runs after all `Update`s (camera). |
| 8 | **Material / Shader** | CSS class / CSS engine | A shader is the drawing program; a material is a shader plus its values (colour, smoothness, emission). Many objects share one material, like a CSS class. |
| 9 | **Inspector** | Devtools props panel | `[SerializeField]` fields become editable. **Saved scene values override the defaults in your code.** |
| 10 | **Play mode** | Dev server with hot reload | ⚠️ **Inspector changes made during Play are discarded when you stop.** Set a Playmode tint so you notice. |

## 3D basics you'll use constantly

- **Axes:** +X right, **+Y up**, +Z forward (Unity is left-handed). Our sea is the plane y = 0 and north is +Z.
- **Rotation** is stored as a **Quaternion** (no gimbal lock). You write it with Euler angles:
  `Quaternion.Euler(pitch, yaw, roll)`. Yaw (Y) rotates clockwise seen from above; a positive pitch (X) tilts the nose **down**.
- **Local vs world:** `transform.localPosition` is relative to the parent; `transform.position` is world space.
  We aim the beam by rotating a pivot (`LampHead`) and tilting its children locally.
- **Camera → world:** `camera.ScreenPointToRay(mousePos)` gives a ray from the eye through the pixel. Intersecting it with
  the sea plane tells you where the player is pointing (M1, formula 1).

## Frame timeline (one rendered frame)

```
 ┌──────────── one frame (e.g. 16.6 ms at 60 fps) ─────────────┐
 │ FixedUpdate ×N (N = 0..k so physics keeps 50 Hz)            │
 │   └─ physics step (PhysX integrates forces, resolves hits)  │
 │ Update            ← input, the beam, timers                 │
 │ LateUpdate        ← camera sway                             │
 │ Render (URP: opaque → sky/fog → transparent → post-FX)      │
 └─────────────────────────────────────────────────────────────┘
```

## Editor survival kit

| Action | How |
|---|---|
| Fly around the Scene view | Hold **right mouse** + WASD/QE; scroll to zoom; **F** focuses the selected object |
| Orbit | **Alt + left mouse** |
| Move / rotate / scale tools | **W / E / R** (with the Scene view focused) |
| Duplicate / rename | `Ctrl+D` / `F2` |
| Play / pause / step | `Ctrl+P` / `Ctrl+Shift+P` / `Ctrl+Alt+P` |
| Reset a component to its code defaults | ⋮ on the component header → **Reset** |
| Keep values tweaked in Play mode | ⋮ → **Copy Component**, stop Play, ⋮ → **Paste Component Values** |
| Console | `Ctrl+Shift+C`. Double-click an error to jump to the line. |
| Performance overlay | Game view → **Stats** button (FPS, triangles, SetPass calls) |

## C# notes for a JS/TS developer

- `struct` is a **value type** (copied on assignment). We use small readonly structs for data passed every frame to avoid
  garbage-collector spikes, which hurt more on WebGL (single thread).
- `[SerializeField] float x = 10f;` is a private field that is still editable in the Inspector. Prefer this over `public` fields.
- Properties: `public float Reach { get; private set; }` is like a JS getter with a private setter.
- `UnityEngine.Vector3` (game code) and `System.Numerics.Vector3` (pure Core code) are different types. Core uses plain
  floats or `System.Numerics`, so it never depends on Unity.
