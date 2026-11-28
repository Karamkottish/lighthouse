# Game design: Lighthouse

## One-liner
You keep the lighthouse **and** the port. By day you inspect incoming ships and decide who may dock;
by night your beam is the only thing the captains can see by.

## Levels (structure decided 2026-11-25)

| Level | Name | Core loop | Status |
|---|---|---|---|
| **1** | **Harbor Clearance** (day) | Ships stop at inspection buoys → click → read the papers (type, cargo, captain + portrait, crew, registry, request: dock or transit) → **Approve / Deny** against the Harbor Bulletin → earn or lose money. 3 shifts that add rules one at a time. | 📄 built: [03-level-1-harbor-clearance.md](03-level-1-harbor-clearance.md) |
| — | **Upgrade Shop** (any time; pauses the game) | 6 upgrades: extra buoys, container cranes (+fees), captains' lounge (+patience), records terminal (license day counter), coast guard cutter (halves fines), Fresnel lens (+light budget for Level 2). Each one is built visibly in the harbor. | 📄 built: [04-upgrade-shop-and-realistic-ships.md](04-upgrade-shop-and-realistic-ships.md) |
| **2** | **Night Watch** (night) | The original plan below: aim and focus the beam so AI captains can see rocks; panic in the dark; nights and hull tokens. A title screen picks Day / Night. | 📄 built: [05-level-2-night-watch.md](05-level-2-night-watch.md) |

**First-time help:** each level starts with a guided tutorial (Sunlight for Level 1, Lamplight for Level 2) that waits for the player
to do each step; replay from MENU. The UI adapts to phones (sm/md), tablets and laptops (lg) and desktops (xl): see
[08-tutorials-and-phones.md](08-tutorials-and-phones.md).

The rest of this document describes **Level 2 (Night Watch)**; Level 1's rules and money are in its own doc.

## Fantasy and tone
Cozy but tense. Rain on the glass, a warm lamp turning in the dark, small ship lanterns bobbing out of the fog.
You never touch the ships; you only **show** them the world. Losing a ship should feel sad, not punishing.

## Camera and space
- One bay, seen from a fixed, slightly swaying, elevated 3/4 camera south of the lighthouse.
- The lighthouse stands on a small island at the origin. The **harbor mouth** is south-west, near the camera. The **open sea** is to the north, fading into fog.
- Ships enter from the fog edge (north arc, about 45 units out) and must reach the harbor mouth.
- Rocks, reefs and buoys are scattered in between and generated from a seed, so each night is different but reproducible.

## Controls
| Action | Mouse / keyboard | Gamepad | Touch |
|---|---|---|---|
| Aim the beam | Point the mouse at the sea, **or** A/D, ←/→ | Left stick X | Drag on the sea |
| Focus (narrow and long ↔ wide and short) | Scroll wheel, **or** W/S, ↑/↓ | RT / LT | WIDE ↔ FAR slider |
| Foghorn: a ring that calms the crews it reaches (more when close; 12 s cooldown) | Space | A / South | HORN button |
| Pause + settings | Esc | Start | MENU button |

## Core rules
1. **Light budget.** The beam always lights the same *area*. A narrow beam reaches far; a wide one stays close
   (formula: `R = √(2A/θ)`, see M1).
2. **Captains only see what is lit.** A captain registers a rock if (a) the rock is inside your beam sector, (b) it is
   within 2.5 units of the ship (close awareness), or (c) lightning is flashing. Seen rocks are **remembered for about 4 s**,
   and the memory fades.
3. **Captains always know roughly where the harbor is** (a compass bearing). If they can see the harbor lights, they steer precisely.
4. **Panic.** While a ship is in the dark its panic rises; while it's lit, panic falls. Panic slows the ship and adds a wobble
   to its steering. At full panic the crew freezes and drifts with the current.
5. **Wreck.** A ship that touches a rock is wrecked: it sinks, costs one **hull token** and leaves debris.
6. **Saved.** A ship that enters the harbor mouth is saved and scores points.

## Captain AI (summary; details in M4/M5)
```
sensors (7-ray fan) ──► "is the hit point lit?" ──► obstacle memory (fades)
                                                      │
harbor bearing ──► seek ─┐                            ▼
                         ├─► weighted steering ◄── avoid (repulsion ∝ 1/distance · confidence)
panic ──► wander noise ──┘            │
                                      ▼
                         ShipCommand (rudder, throttle) ──► boat physics
```

## Progression: nights
| Night | Ships | Max at once | Rocks | Fog density | Storm |
|---|---|---|---|---|---|
| 1 | 4 | 1 | 6 | 0.016 | light rain |
| 2 | 6 | 2 | 9 | 0.018 | rain |
| 3 | 8 | 2 | 12 | 0.020 | rain + wind |
| 4 | 10 | 3 | 14 | 0.022 | lightning |
| 5+ | +2 per night | +1 every 2 nights | +2 | +0.002 (cap 0.03) | full storm |

**The storm (M7, [06-m7-the-storm.md](06-m7-the-storm.md))** adds, per night: a **current** across the route (0 / 0.15 / 0.25 / 0.30 m/s,
then +0.03, max 0.45). Captains crab into it, frozen crews drift with it. **Lightning** from night 4 (every ~22 s, then more often):
each strike shows captains **every rock for 0.5 s**, and its thunder (≈3 s per km later) shakes the camera and adds panic.
Rain and waves grow too. Same seed → same weather on a retry.

Hull tokens: **3 per night**. Lose them all and the night fails, but you can retry the same seed.

## Scoring
- Ship saved: **+100**
- Calm bonus: **+50** if the ship's average panic was below 0.3
- Close call: **+25** if it passed within 1.5 units of a rock without wrecking
- Perfect night (no wrecks): **×1.5**
- Best night survived and best single-night earnings are saved locally and shown on the title screen (M8).

## Feel targets
- Beam rotation feels heavy but responsive: exponential smoothing with sharpness about 8 (≈ 0.3 s to settle).
- Ships are slow and readable (2–4 units/s). Nothing happens faster than you can react.
- The player should be able to keep 2–3 ships safe by switching the beam between them. That's the core skill.

## Out of scope (on purpose)
No ship control, no economy or upgrades tree, no multiplayer. Keep the scope finishable.
