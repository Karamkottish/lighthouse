# Architecture

## Main rule: game logic is plain C#, Unity only renders and simulates physics

```
 Player input ──► LighthouseBeam ──► BeamSector (origin, direction, spread, reach)
                                          │  shared, read-only
                                          ▼
 Ship ── ShipSensors (raycasts) ──► IsLit? ──► ObstacleMemory ──► CaptainBrain ──► ShipCommand
  ▲                                                                                  │
  └────────────────────────── ShipController (Rigidbody forces) ◄────────────────────┘
```

- **MonoBehaviours** (`Lighthouse.Game`) read input, do raycasts, move rigidbodies, draw things.
- **Decisions and maths** (`Lighthouse.Core`) are plain C# with **no `UnityEngine`**. The asmdef sets
  `noEngineReferences: true`, so the compiler refuses any Unity type there. That makes the captain AI,
  panic model and beam maths unit-testable with NUnit, just like testing a pure function in JS.
- A ship never knows *who* steers it: `ShipController` asks an `ICaptain` for a `ShipCommand (rudder, throttle)`.
  Swapping the captain (test captain, AI captain, a "perfect" debug captain) needs no change to the ship.

## Assemblies

| Assembly | Folder | References | Contains |
|---|---|---|---|
| `Lighthouse.Core` | `Assets/Scripts/Core` | nothing (System only) | `BeamMath` (M1); `BeamSector`, `ShipCommand`, `ICaptain` (M2/M4); `ObstacleMemory`, `PanicModel`, `CaptainBrain` (M5); `NightSchedule`, `ScoreKeeper` (M6) |
| `Lighthouse.Game` | `Assets/Scripts/Game` | Core, `Unity.InputSystem`, URP Core + Universal runtime (M8) | `LighthouseBeam`, `BeamInput`, `BeamConeMesh`, `CameraSway` (M1); `ShipController`, `Harbor` (M2); `RockField`, `LowPolyRockMesh` (M3); `ShipSensors` (M4); `ShipSpawner`, `GameDirector`, HUD (M6) … |
| `Lighthouse.Editor` | `Assets/Scripts/Editor` | Game, URP runtime (Editor platform only) | `SetupUtil`, `M1SetupMenu`, `M2SetupMenu`: the one-click "Lighthouse" menu. Never included in the web build. |
| `Lighthouse.Tests` (M5) | `Assets/Tests` | Core, NUnit | EditMode unit tests |

### What exists so far

| Milestone | Core (pure C#) | Game (MonoBehaviours) |
|---|---|---|
| M1 | `BeamMath` | `LighthouseBeam`, `BeamInput`, `BeamConeMesh`, `CameraSway` |
| M2 | `ShipCommand`, `ICaptain` + `CaptainContext`, `ShipMath`, `WaypointCaptain` | `ShipController`, `ShipBob`, `ShipSpawner`, `HarborMouth`, `HarborLight` |
| M2½ | `GerstnerWave`, `OceanMath` (displacement, HeightAt, Fresnel, mesh warp) | `OceanSurface`, `TimeOfDay`; shaders `Lighthouse/Ocean`, `Lighthouse/SkyGradient` (Assets/Shaders) |

| L1 | `ShipTypes` (+ `CargoCatalog`, `World`), `ShipProfile`, `Regulations` (Evaluate = truth), `ShipGenerator`, `ClearanceLedger`, `ShiftPlan`, `PortraitGenerator` | `ClearanceDirector`, `ClearanceUI` (UI Toolkit: `Assets/UI/Clearance.uxml` + `.uss`), `ShipIdentity`, `ShipDressing`, `FloatOnOcean` |

| L1½ | `Upgrades` (`UpgradeCatalog`, `UpgradeState`, `IKeyValueStore`), `MeshData`, `HullGenerator`, `ShipBlueprints` | `ShipModelBuilder` (+ `OwnedMesh`, `Spinner`), `ShipMaterialSet`, `BaseUpgradeVisuals`, `UpgradeShopUI`, `PlayerPrefsStore`; editor: `UpgradeSetupMenu`, `BuildMenu` (Windows .exe) |

| L2 | `BeamSector`, `SensorMath`, `ObstacleMemory`, `PanicModel`, `CaptainBrain`, `CaptainSenses`, `NightPlan`, `NightScore`, `RockFieldGenerator`, `RockMesh` | `NightShip`, `NightWatchDirector`, `RockField` (+ `WreckHazard`), `NightWatchUI`, `LevelManager`; `IUpgradeShopBackend` lets one shop serve both levels |

| M7 | `StormSettings`, `StormPlan`, `StormCurrent`, `LightningSchedule`, `LightningStrike`, `LightningBolt`; `ShipMath.CrabBearing`; `PanicModel.Startle` | `StormDirector`, `LightningBoltView`; `OceanSurface.Current`, `TimeOfDay.SetFlash`; shaders `Lighthouse/BeamVolume`, `Lighthouse/Glow`; editor: `M7StormSetupMenu` |

| M8 | `FoghornModel`, `PanicModel.Calm`, `GameSettings` (+ decibel volume) | `FoghornController`, `GameSettingsService` (+ `UiPointer`), `QualityApplier`, `SettingsMenu`; global shader keyword `LIGHTHOUSE_LOW_QUALITY`; editor: `M8ToolsSetupMenu` |

| M8½ | `TutorialStep`, `TutorialScripts`, `TutorialProgress` | `TutorialRunner`, `ResponsiveLayout` (breakpoint classes + UI scale + safe area), `CameraFit`; `Responsive.uss`; editor: `TutorialAndPhoneSetupMenu` |

| M9 | `Synth` (noise, filters, oscillators, envelopes, loops), `SoundBank` (15 recipes); `GameSettings` + ambience/captions/reduce motion/text size | `AudioDirector`, `JuiceDirector`, `UiAnim`; editor: `M9SoundJuiceSetupMenu` |

| M10 | `AppIcon` (SDF-painted icon) | FPS overlay in `SettingsMenu`; web page template `Assets/WebGLTemplates/Lighthouse`; editor: `ShipItMenu` (player settings, web build + zip), `BuildMenu` (Windows + zip); `tools/publish-web.ps1` (gh-pages) |

| M11 | `AppIcon` styles (square / adaptive layers) + `PaintFeatureGraphic` | `PerformanceGovernor` (frame rate per platform, adaptive render scale); editor: `MobileStoreMenu` (Android .aab / test .apk / iOS export), `IosPostProcess` (`#if UNITY_IOS`); `Assets/Plugins/iOS/PrivacyInfo.xcprivacy` |

**Platform code is guarded:** anything that needs the Android or iOS module (`UnityEditor.Android`, `UnityEditor.iOS.Xcode`, `Handheld`) sits in
`#if UNITY_ANDROID` / `#if UNITY_IOS`, so the project compiles with only the Web and Windows modules installed.

**Audio and juice are observers:** `AudioDirector` and `JuiceDirector` only subscribe to events the game already raises
(`Sounded`, `Thundered`, `ShipSaved`, `ShipWrecked`, `ShipArrived`, `Decided`, UI clicks). Remove them and the game still plays.

**Responsive UI without @media:** `ResponsiveLayout` measures the screen in logical px and adds `bp-sm/md/lg/xl`, `is-portrait`,
`is-short` to every document root; `Responsive.uss` (included by every UXML) rearranges with descendant selectors.

**Settings are a tiny global store:** `GameSettingsService.Current` (lazy-loaded from PlayerPrefs) + `Save()` + a `Changed` event.
Readers (`LighthouseBeam`, `QualityApplier`, `NightWatchUI`) never hold their own copy, so they can't disagree.

**Weather is data, the water moves:** the storm never pushes ships directly. It sets `OceanSurface.Current`; every
`ShipController` applies drag *relative to the water*, and every captain reads the same current to crab against it.
One value, two consumers that can't disagree (the same idea as the CPU/GPU ocean twin).

**Levels in one scene:** each level is a set of GameObjects (director, UI, props) that start inactive; `LevelManager`
switches one set on and sets day/night. "Back to level select" reloads the scene.

**Procedural geometry rule:** ship and building shapes are generated in Core as engine-free `MeshData`
(System.Numerics) and only converted to `UnityEngine.Mesh` at the edge (`ShipModelBuilder`). Runtime ships use temporary
meshes freed by `OwnedMesh`; editor-built scenery is saved as mesh assets in `Assets/Generated`.

**Platforms:** one codebase for Web (Mobile quality level) and Windows (PC quality level). Platform-specific bits stay in
`#if` blocks (e.g. the Quit button is hidden on WebGL).

**Single-source-of-truth rule (Level 1):** whether a ship is legitimate is never stored. `Regulations.Evaluate(ship)`
computes it from the same facts the player sees, so the generator, the scoring and the explanation toast can never disagree.

**CPU/GPU twin rule:** the ocean's wave maths exists twice, in `Ocean.shader` (GPU, to draw) and in
`OceanMath` (CPU, for gameplay). Both read the same wave settings from `OceanSurface` and the same clock
(`_OceanTime`). Change one, change the other.

Core uses `float` parameters (and later `System.Numerics.Vector2`) instead of `UnityEngine.Vector3`, so it stays engine-free.

## Coordinate conventions

| Thing | Convention |
|---|---|
| World up | +Y. The sea is the plane **y = 0**. |
| North | +Z (the open sea). The harbor is to the south-west, near the camera. |
| Yaw / bearing | Degrees, 0 = +Z, 90 = +X, **clockwise seen from above** (matches Unity's Y rotation) |
| Ships | Move on the XZ plane. Rigidbody Y position and X/Z rotation are frozen; bobbing is visual only. |

## Update rates

| Thing | Where | Rate |
|---|---|---|
| Beam aim and focus | `Update` (input feel) | every frame |
| Boat physics | `FixedUpdate` | 50 Hz |
| Captain decisions | `FixedUpdate`, thinking every 0.1 s | 10 Hz (cheap and calm-looking) |
| Sensor raycasts | inside the captain tick | 10 Hz × 7 rays × ships |

## WebGL constraints we design around
- Single thread, no `System.IO`, no blocking calls. Saving uses `PlayerPrefs` (IndexedDB in the browser).
- Few real lights: the beam spot, the moon and 2 harbor lights. Ship lanterns and buoys are **emissive + bloom**, not lights.
- Forward rendering path, no shadows in M1–M6 (we'll evaluate one shadowed spot later).
- Avoid per-frame allocations (structs, preallocated arrays, no LINQ in hot paths).
- Keyboard needs canvas focus: the player clicks the game once.
