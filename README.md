# Lighthouse

A calm, atmospheric 3D game for the web (Unity 6, URP 3D, WebGL).
You are the keeper of a lighthouse on a stormy bay. Ships come out of the fog heading for the harbor, but their
captains **can only see what your beam shows them**. Swing and focus the light to reveal rocks, calm panicking crews
and guide every ship home before dawn.

- **Easy to medium**: one scene, primitives plus procedural meshes, simple maths.
- **The interesting part**: every ship has a small AI captain. It uses steering behaviours, has a short memory of
  rocks it has seen, and its panic grows in the dark. All of it is plain C# that you can unit-test.
- **No external or paid assets**: built-in shapes, procedural meshes and textures, URP lights, fog, post-processing,
  particles and Shader Graph.

> ▶ **Play in your browser** (after the first publish, docs/10): **https://karamkottish.github.io/lighthouse/**: desktop or phone.

---

## Where things are

| Path | What |
|---|---|
| [docs/game-design.md](docs/game-design.md) | 🎮 Game design: rules, controls, ships, captains, nights and scoring |
| [docs/visual-style-guide.md](docs/visual-style-guide.md) | 🎨 The **Stormlight** look: palette, lighting, fog, post-processing, materials, motion, UI, performance, plus a **per-milestone visual checklist** |
| [docs/architecture.md](docs/architecture.md) | 🧱 Code architecture, data flow, assemblies, maths overview |
| [docs/00-unity-crash-course.md](docs/00-unity-crash-course.md) | Unity concepts compared to web development, editor survival kit |
| [docs/01-milestone-1-the-bay.md](docs/01-milestone-1-the-bay.md) | **M1**: project setup, the bay at night, a lighthouse with an aimable, focusable beam |
| [docs/02-milestone-2-ships.md](docs/02-milestone-2-ships.md) | **M2**: ship physics, captains, the Ship prefab, harbor with nautical lights, bobbing and wakes |
| [docs/03-level-1-harbor-clearance.md](docs/03-level-1-harbor-clearance.md) | 🛃 **Level 1: Harbor Clearance**: rules, money, UI Toolkit (UXML ≈ HTML, USS ≈ CSS), procedural captain portraits |
| [docs/04-upgrade-shop-and-realistic-ships.md](docs/04-upgrade-shop-and-realistic-ships.md) | 🏗 **Upgrade Shop**, lofted procedural ship hulls, harbor buildings, and the **Windows .exe** build |
| [docs/05-level-2-night-watch.md](docs/05-level-2-night-watch.md) | 🌙 **Level 2: Night Watch**: lit-sector test, ray–circle sensors, captain memory, steering behaviours, panic with hysteresis, procedural rocks |
| [docs/06-m7-the-storm.md](docs/06-m7-the-storm.md) | ⛈ **M7: The Storm**: current and crab angle, Poisson lightning, thunder delay, fractal bolts, the volumetric beam shader |
| [docs/07-m8-keepers-tools.md](docs/07-m8-keepers-tools.md) | 📯 **M8: Keeper's Tools and Settings**: foghorn ring and falloff, settings/pause menu, decibel volume, Graphics Low/High, touch controls |
| [docs/08-tutorials-and-phones.md](docs/08-tutorials-and-phones.md) | 📱 **Tutorials + phone layout**: guided Sunlight / Lamplight tutorials, sm · md · lg · xl breakpoints, safe areas, FOV fit for iPhone and Android |
| [docs/09-m9-sound-and-juice.md](docs/09-m9-sound-and-juice.md) | 🔊 **M9: Sound and Juice**: a synthesizer in C# (oscillators, filters, noise colours, envelopes, loops), 3D audio, floating rewards, captions and accessibility |
| [docs/10-m10-ship-it.md](docs/10-m10-ship-it.md) | 🚀 **M10: Ship it**: app icon, web page template, web + Windows builds, GitHub Pages / itch.io, performance pass |
| [docs/11-mobile-stores.md](docs/11-mobile-stores.md) | 📱 **M11: Any device + Play Store / App Store**: adaptive resolution, battery saver, Android App Bundle, iOS export, signing, privacy manifest, store listing |
| [store/](store/) | Store art painted by code (icons, adaptive layers, feature graphic) and `listing.md` (texts within every limit) |
| [docs/ocean-and-daylight.md](docs/ocean-and-daylight.md) | 🌊 **Ocean + Daylight**: hand-written Gerstner-wave ocean shader, ships riding the waves, sky, Day/Night presets (Day for now) |
| [Assets/Scripts/](Assets/Scripts/) | Source laid out exactly like a Unity project: copy it into `<YourProject>/Assets/` |
| [tools/copy-to-unity.ps1](tools/copy-to-unity.ps1) | Copies `Assets/Scripts`, `Shaders`, `UI`, `WebGLTemplates` and `docs` into the Unity project (adds and overwrites, never deletes) |
| [tools/publish-web.ps1](tools/publish-web.ps1) | Publishes the web build to the `gh-pages` branch (GitHub Pages) |

> **Your Unity project:** `C:\Dev\Lighthouse\My project (1)` (outside OneDrive). Each milestone also has a one-click
> **Lighthouse → M# · …** menu in Unity that performs its setup steps; the docs explain every value it sets.
>
> **Why outside OneDrive:**
> OneDrive tries to sync the huge `Library/` folder and locks files while Unity writes them.

---

## Roadmap

| # | Milestone | Status |
|---|---|---|
| M1 | **The Bay at Night**: project setup, lighthouse, sea, fog, rain, aim and focus the beam | ✅ done |
| M2 | **Ships that Sail**: boat physics, `ICaptain` → `ShipCommand`, harbor goal, lanterns and wakes | ✅ done |
| M2½ | **Ocean + Daylight**: Gerstner waves (GPU + CPU), ships float on them, sky, Day/Night presets | ✅ done |
| **L1** | **Level 1: Harbor Clearance**: inspect ships (cargo, captain portrait, crew, registry, dock/transit), approve/deny, earn money | ✅ done |
| L1½ | **Upgrade Shop + realistic 3D ships + Windows PC build** | ✅ done |
| **L2** | **Level 2: Night Watch**: AI captains see only what your beam lights; rocks, panic, wrecks, nights; title/level select | ✅ done |
| | *Level 2: Night Watch delivered M3–M6 below; M7 adds the storm to it* | |
| M3 | **Rocks, Reefs and Wrecks**: procedural low-poly rocks, bay layout from a seed, wreck sequence, buoys | ✅ in L2 |
| M4 | **Seeing in the Dark**: beam-sector "is it lit?" test, ship sensor fan, captain memory, Captain's View panel | ✅ in L2 |
| M5 | **The Captain's Brain**: steering behaviours (seek, avoid, wander), panic model, unit tests | ✅ in L2 |
| M6 | **A Night's Shift**: spawner, nights/waves, score, lives, HUD, night summary, main menu | ✅ in L2 |
| M7 | **The Storm**: nightly weather (rain, current, rougher sea), lightning reveals + thunder, hand-written volumetric beam shader | ✅ done |
| M8 | **Keeper's Tools and Settings**: foghorn, settings/pause menu (Graphics Low/High, volume, controls), touch focus slider, best-night records | 📄 docs + code ready |
| M8½ | **Tutorials + phone layout**: guided tutorials for both levels; sm / md / lg / xl responsive UI, safe areas, camera FOV fit | 📄 docs + code ready |
| M9 | **Sound and Juice**: 15 synthesized sounds + ambience, floating rewards, sparkles, UI animation, captions, text size, reduce motion | ✅ done |
| M10 | **Ship it**: app icon, branded web page, web + Windows builds (zips), GitHub Pages / itch.io publishing, FPS overlay, v1.0.0 | 📄 docs + code ready |
| M11 | **Any device + app stores**: performance governor (adaptive resolution), battery saver, mobile lifecycle, Android App Bundle, iOS Xcode export, icons for every store, privacy manifest + policy, store listing | 📄 docs + code ready |

**Visuals are part of every milestone, not just the end.** No milestone counts as done until the
[visual checklist](docs/visual-style-guide.md#-per-milestone-visual-checklist-run-before-saying-done) passes.
Progress is tracked in the **Nova** project "Lighthouse".

Each milestone doc has four parts: (a) exact editor clicks and Inspector values, (b) full scripts with *why* comments,
(c) a "test it" checklist, and (d) common errors and fixes. Each formula appears as math, then code, then a worked numeric example.
