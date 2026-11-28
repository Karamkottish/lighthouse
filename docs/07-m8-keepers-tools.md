# M8: Keeper's Tools and Settings

**The idea:** the keeper gets a second tool and the game gets the "grown-up" bits every real game has.
- **Foghorn** (Level 2): Space, gamepad A or the **HORN** button. A calm-coloured ring rolls out from the lighthouse across the
  waves. Every crew it passes loses some panic, more if they're close. A frozen crew near the tower moves again. It needs 12 s to recharge.
- **Settings and pause menu** (every screen): **MENU** button, **Esc** or gamepad **Start**. Graphics **High / Low**, sound volume
  (in decibels), beam turn speed, invert scroll, touch controls, and **reset all progress**. The game pauses while it's open.
- **Touch controls:** on touch screens a **WIDE ↔ FAR** focus slider appears above the HORN button. Drag on the sea to aim.
  Fingers and mice on any button or slider no longer swing the beam.
- **Saving:** settings, plus your Level 2 **best night** and **best single-night earnings**, shown on the title screen.

**New concepts:** expanding wave fronts and frame-rate-independent event detection, inverse-square falloff, cooldowns,
decibels and perceived loudness, global shader keywords and shader variants, layered post-processing volumes, UI hit-testing
(screen → panel coordinates), keyboard focus pitfalls, and a "global store" for settings (like Redux/Zustand in a web app).

---

## 1. Do it

1. Copy:
   ```powershell
   powershell -ExecutionPolicy Bypass -File "C:\Users\karam\OneDrive\Desktop\web-game\tools\copy-to-unity.ps1" -UnityProject "C:\Dev\Lighthouse\My project (1)"
   ```
2. Click into Unity and wait for the compile. The **Console must show no errors**. The ocean and beam shaders recompile with a new
   Low variant; the first import can take a minute.
3. **Lighthouse → M8 · Keeper's tools + settings**. It re-runs M7 (and everything before it), then:
   - adds **Foghorn** (FoghornController) inside *Level 2 - Night Watch*, with the **M_Calm** ring material (`#7FE3FF` × 2.5),
   - links the Night Watch HUD to the foghorn (HORN button) and to the beam (touch slider),
   - adds **Settings** (always active): the MENU button, the pause/settings panel, and **QualityApplier**.
4. Play. The **MENU** button sits top-right, even on the title screen. Pick **Night Watch** and press **Space** when a crew turns orange.
5. To test touch controls on a PC: MENU → Touch controls → **ON**.

### Files

```text
Core/NightWatch/Foghorn.cs        FoghornModel: ring radius, crossing test, calm falloff, cooldown
Core/NightWatch/CaptainBrain.cs   + PanicModel.Calm
Core/Settings/GameSettings.cs     settings data, load/save (IKeyValueStore), decibel volume
Core/Upgrades/Upgrades.cs         UpgradeState.Key is public (used by "reset all progress")
Game/NightWatch/FoghornController.cs  input, ring on the waves, calming ships
Game/Settings/GameSettingsService.cs  the shared settings "store" + UiPointer (is the pointer on UI?)
Game/Settings/QualityApplier.cs   Graphics Low/High + volume → shader keyword, post-FX override, rain cap, AudioListener
Game/Settings/SettingsMenu.cs     the pause/settings panel
Game/Beam/LighthouseBeam.cs       turn-speed and invert-scroll settings, UI guard, Focus01 / SetFocus01, waits while paused
Game/NightWatch/NightWatchUI.cs   HORN button + recharge bar, touch slider, "calmed" marker flash
Game/NightWatch/NightWatchDirector.cs, LevelManager.cs   best night / best earnings, safe progress reset
Game/Upgrades/UpgradeShopUI.cs    AnyOpen / LastClosedFrame (so Esc closes the shop without opening the menu)
Shaders/Ocean.shader, BeamVolume.shader   + LIGHTHOUSE_LOW_QUALITY variant
UI/Settings.uxml/.uss, NightWatch.uxml/.uss (tools)
Editor/M8ToolsSetupMenu.cs        (M7StormSetupMenu.Build is reused)
Lighthouse.Game.asmdef            + Unity.RenderPipelines.Universal.Runtime (for the Bloom / FilmGrain override)
```

---

## 2. The maths, with numbers

### Formula 1: the foghorn's ring, and catching it at any frame rate

**Math.** The sound front is a circle growing at speed v: **r(t) = v·t** (v = 15 m/s, slowed from the real 343 m/s so you can *see* it
travel). A ship at distance d from the tower hears it when r passes d. Frames are discrete, so "r == d" never happens exactly.
Instead, each frame checks the interval the front swept during that frame:

```text
heard  ⇔  r_previous < d ≤ r_now
```

The intervals (0, r₁], (r₁, r₂], … tile the line with no gaps and no overlaps, so every distance is hit **exactly once**, at any frame rate.

**Code.** `FoghornModel.Tick(dt)` moves `previous → current`; `Crossed(d) => d > previous && d <= current`.

**Worked example.** A ship 20 m out hears the horn at t = 20 / 15 = **1.33 s**, and the ring fades out at 45 m after **3 s**.
Measured at 144, 60, 20 and 3 fps (dt = 0.007 … 0.31 s): every distance from 1 to 45 m was crossed exactly once ✓.
At 3 fps the "heard at" time snaps to the next frame (1.55 s), but it's still heard once, never twice, never skipped.

### Formula 2: how much it calms (a soft inverse-square law)

**Math.** Sound intensity falls with the square of distance (the same energy spread over a sphere 4πd²). Pure 1/d² is infinite at d = 0,
so we use a softened version with a "half distance" d½:

```text
calm(d) = C₀ / (1 + (d / d½)²)          C₀ = 0.6,  d½ = 16 m
```

| d | 0 | 8 m | 16 m | 24 m | 32 m | 45 m |
|---|---|---|---|---|---|---|
| panic removed | 0.60 | 0.48 | **0.30** | 0.19 | 0.12 | 0.07 |

**Worked example: who gets unfrozen?** A frozen crew (panic 1) starts moving again only below 0.75 (M5's hysteresis), so it needs
calm ≥ 0.25: 1 + (d/16)² ≤ 2.4, so **d ≤ 16·√1.4 = 18.9 m**. A frozen ship at 16 m drops to 0.70 and sails on. One at 24 m drops
to 0.81 and stays frozen. **The horn rescues crews near the tower; out in the bay you still need the light.**

### Formula 3: the cooldown bar

**Math.** charge = 1 − (time left / 12 s), shown as the width of the bar under the HORN button (`Length.Percent(charge·100)`).

**Worked example.** 3 s after a blast: 1 − 9/12 = **25%**. The button is dim while charging and lights up cyan at 100%.

### Formula 4: does the horn make the beam pointless? (simulation)

Same storm simulation as M7 (40 rock fields × 6 ships per night). The keeper sounds the horn whenever it's ready and the crew's panic is above 0.5:

| Keeper | Night 3 | Night 5 | Night 7 | Night 9 |
|---|---|---|---|---|
| Lit a third of the time | 87.9% docked, 2.9% froze | 80.0%, 4.6% | 76.7%, 14.2% | 75.4%, 9.2% |
| … + foghorn | 88.3%, **1.2%** | 81.7%, **2.5%** | 77.9%, **8.3%** | 76.2%, **4.2%** |
| Never lit, foghorn only | 1.2% docked | 0.8% | 0% | 0% |

The horn roughly **halves frozen crews** and saves a few more ships. On its own it saves almost nobody, because calm captains still
can't see the rocks. That's the intended role: a support tool, not a replacement for the beam.

### Formula 5: a volume slider in decibels

**Math.** We hear loudness logarithmically: about **−10 dB sounds half as loud**. A linear slider (gain = s) puts almost all the
audible change in its bottom few percent (gain 0.5 is only −6 dB). So the slider is linear in **decibels**:

```text
dB = 40·(s − 1)          gain = 10^(dB / 20)          (s = 0 → muted)
```

| slider | 0% | 25% | 50% | 75% | 80% (default) | 100% |
|---|---|---|---|---|---|---|
| dB | muted | −30 | −20 | −10 | −8 | 0 |
| gain (AudioListener.volume) | 0 | 0.032 | 0.100 | 0.316 | 0.398 | 1.000 |

**Worked example.** Moving the slider by one quarter (25%) changes the volume by 10 dB, which sounds **half (or twice) as loud**.
The slider *feels* even. M9 adds the sounds; the setting already works.

### Formula 6: what Graphics: Low saves

| Cost | High | Low |
|---|---|---|
| Ocean, per pixel | recompute 4 Gerstner waves (4 sin + 4 cos) + 3 ripple cosines for the normal | use the vertex shader's normal (interpolated): **0** extra trig |
| Beam, per pixel | 2 value-noise lookups (16 hashes) for mist and rain streaks | none |
| Post-processing | bloom (several blur passes) + film grain | both off (a priority-100 Volume overrides them) |
| Rain | up to 1500 particles | up to 500 |

**Worked example.** At 1280×720 the sea covers about 60% of the screen: 0.6 × 921,600 ≈ **553k pixels**, each saving ~11 trig calls,
so about **6 million fewer** per frame. That matters on a phone GPU.

**How it switches:** `#pragma multi_compile _ LIGHTHOUSE_LOW_QUALITY` makes Unity compile **two versions** (variants) of each shader;
`Shader.EnableKeyword("LIGHTHOUSE_LOW_QUALITY")` picks the cheap one for every material at once, with no material edits.
The post-FX override is a **separate runtime Volume with a higher priority**, so the Day/Night profile assets are never modified
(changing assets at runtime in the editor would permanently save the change).

### Formula 7: is the pointer on the UI? (screen → panel coordinates)

**Math.** The Input System measures the pointer from the **bottom-left** in pixels; UI Toolkit panels measure from the **top-left** in
**scaled** units. With *Scale With Screen Size* (reference 1920×1080, match 0.5), the scale is the geometric mean of the width and height ratios:

```text
scale = 2^( ½·log₂(W/1920) + ½·log₂(H/1080) ) = √( (W/1920)·(H/1080) )
panel = ( x / scale,  (H − y) / scale )
```

**Worked example.** A 1280×720 window: scale = √(0.667 · 0.667) = **0.667**. A click at screen (1200, 60), near the bottom-right corner,
becomes panel (1200 / 0.667, (720 − 60) / 0.667) = **(1800, 990)** in the 1920×1080 layout: right on the HORN button, so the beam ignores it.
`RuntimePanelUtils.ScreenToPanel` does the scaling. We only flip y. All our UIDocuments share one PanelSettings asset, so they draw into
**one panel**, and one `panel.Pick` answers for every screen.

---

## 3. Gotchas worth knowing (web-dev comparisons)

- **Focused buttons eat the Space bar.** After you click a UI Toolkit button it keeps keyboard focus, and Space or Enter "clicks" it
  again (like a focused `<button>` in HTML). Space is the foghorn, so every HUD and settings button sets `focusable = false`.
- **One Esc, two listeners.** The shop and the settings menu both listen for Esc. The shop records the frame it closed on
  (`LastClosedFrame`), and the settings menu ignores Esc on that frame. Same idea as `event.stopPropagation()`.
- **Reset happens after the reload.** The level directors save money in `OnDestroy`. If we wiped PlayerPrefs first, the unloading scene
  would write the old money straight back. So "Reset all progress" sets a static flag, reloads, and wipes in the new scene's `Start`.
- **The settings "store".** `GameSettingsService.Current` is a lazily loaded singleton. `Save()` writes PlayerPrefs and fires `Changed`;
  `QualityApplier` and the HUD subscribe to it. Change once, everything updates.
- **Pausing.** Menus set `Time.timeScale = 0`. Physics, `Time.deltaTime`, the storm and the horn all stop, but the UI still works.
  The settings menu restores *exactly* the previous time scale, so opening it on top of the shop and closing it keeps the shop paused.

## 4. Test it ✅

- [ ] **MENU** (top-right) and **Esc** open "PAUSED" on the title screen, in Level 1 and in Level 2; ships and the storm freeze; **Resume** or Esc continues.
- [ ] Graphics **LOW**: the water loses its fine sparkle, the beam is smooth (no mist or streaks), no bloom glow on lanterns, less rain.
      **HIGH** brings it all back instantly. Restart Play: the choice is remembered.
- [ ] Volume: the note shows %, dB and gain (e.g. 75% = −10 dB = 0.32).
- [ ] Beam turn speed ×2: A/D and the mouse swing faster. Invert scroll: wheel down now narrows the beam.
- [ ] Night Watch: the **HORN** button (bottom-right) is bright cyan when ready. **Space**: a cyan ring rolls out over the waves (riding them,
      not clipping), the camera rumbles, markers it passes flash with a cyan border and cool down, and the button dims and refills over 12 s.
- [ ] Let a ship near the tower freeze ("!!"), then sound the horn: it moves again. A frozen ship far out stays frozen; light it.
- [ ] Touch controls **ON**: the WIDE ↔ FAR slider appears; dragging it focuses the beam, and dragging it does **not** swing the beam.
      Scroll the wheel: the slider follows.
- [ ] Clicking HUD buttons never moves the beam; pressing Space after clicking UPGRADE SHOP doesn't reopen the shop.
- [ ] Shop open → Esc closes the shop only (the menu doesn't pop up).
- [ ] Survive a night → LEVELS → the Night Watch card shows "best: survived night N, $X in one night".
- [ ] MENU → **Reset all progress** → click again within 4 s: back to the title, money $0, Shift 1, Night 1, upgrades gone, settings kept.
- [ ] Visual checklist: the horn ring is cold cyan (`calm`), never warm; new buttons use the palette; readable at 1280×720 and phone size.

## 5. Common errors and fixes 🛠

| Symptom | Cause | Fix |
|---|---|---|
| Pink ocean or beam after copying | Shader compile error in the new variant | Check the Console; copy again; re-import Assets/Shaders |
| No MENU button | The M8 menu wasn't run (no "Settings" object) | Run **Lighthouse → M8 · Keeper's tools + settings** |
| HORN button does nothing | Night Watch UI isn't linked to the Foghorn | Re-run the M8 menu (it re-links); a re-run of Level 2 or M7 alone removes the Foghorn |
| Space does nothing | Night not running (summary showing) or the game is paused | Expected; the horn works only during a night |
| Space opens the shop | A HUD button kept keyboard focus (old UI file) | Copy again: buttons are set to `focusable = false` in code |
| Error: `Bloom` / `FilmGrain` not found | `Lighthouse.Game.asmdef` lacks the URP Universal reference | Copy again (the asmdef now references `Unity.RenderPipelines.Universal.Runtime`) |
| The editor stays "Low" after Play | Global keyword left on | `QualityApplier.OnDisable` clears it; enter and exit Play once |
| Reset didn't clear money | Old build without the post-reload wipe | Copy again; the wipe runs in `LevelManager.Start` |
