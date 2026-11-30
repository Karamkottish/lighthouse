# M10: Ship it

**The idea:** get Lighthouse out of the editor and onto other people's screens: a **web build** anyone can open on a laptop or phone
(GitHub Pages and/or itch.io), and a **Windows .exe** in a zip. Plus the finishing touches a real release needs: an **app icon**, a
**branded loading page**, a **version number**, and a **performance pass** with an on-screen FPS meter.

**New concepts:** build pipelines, WebAssembly and compression, HTTP caching, WebGL page templates, devicePixelRatio and fill rate,
frame-time budgets, moving averages, git worktrees and deploy branches, and release checklists.

---

## 1. What's new

| Piece | What it does |
|---|---|
| **App icon** (`Core/Branding/AppIcon.cs`) | Painted in code with signed distance functions, like the captain portraits: night sky, sea line, rock, striped tower, glowing lamp, beam. Used for the .exe, the browser tab and the template preview. |
| **Web page template** (`Assets/WebGLTemplates/Lighthouse`) | Full-window canvas on every device; safe-area padding for notches; a loading screen in the game's palette with a progress bar; friendly error banners; no page scrolling or zooming (wheel, Space, arrows, pinch, long-press); keyboard focus on first tap; phones render at ≤ 2× pixel density. |
| **Lighthouse → M10 · 1. Player settings + icon** | Name *Lighthouse*, version **1.0.0**, icon, web template, gzip + decompression fallback, data caching, hashed file names. |
| **Lighthouse → M10 · 2. Build for the web (+ zip)** | `Builds/Web` + `Builds/Lighthouse-Web.zip` (ready for itch.io). |
| **Lighthouse → Build · Windows PC (.exe)** | Now also sets the icon/version and makes `Builds/Lighthouse-Windows.zip`. |
| **tools/publish-web.ps1** | Publishes `Builds/Web` to the **gh-pages** branch → `https://karamkottish.github.io/lighthouse/`. |
| **FPS overlay** | **F3** or MENU → *Show FPS*: frames per second, frame time, worst recent frame, breakpoint, resolution. Turns red under 60 FPS. |
| **Version label** | `v1.0.0`, bottom-right of the title screen. |

## 2. Do it

### 2.1 Copy and prepare

1. Copy (now also copies `Assets/WebGLTemplates`):
   ```powershell
   powershell -ExecutionPolicy Bypass -File "C:\Users\karam\OneDrive\Desktop\web-game\tools\copy-to-unity.ps1" -UnityProject "C:\Dev\Lighthouse\My project (1)"
   ```
2. Wait for the compile. (No scene rebuild needed: the version label and the FPS setting live in the UI files.)
3. **Lighthouse → M10 · 1. Player settings + icon.** Check *Edit → Project Settings → Player*: the icon shows top-right; under the **Web** tab →
   *Resolution and Presentation* → WebGL Template, **Lighthouse** is selected (with the icon as its thumbnail).

### 2.2 Build for the web

4. **Lighthouse → M10 · 2. Build for the web (+ zip).** The first build takes **5–15 minutes** (C# → C++ with IL2CPP → WebAssembly). Later ones are faster.
   The Console ends with `Web build OK … MB` and opens the `Builds` folder.

### 2.3 Test it locally (and on your phone)

A Unity web build must be served over **http://**; opening `index.html` as a file doesn't work. Python is already installed on your PC:

```powershell
cd "C:\Dev\Lighthouse\My project (1)\Builds\Web"
python -m http.server 8000 --bind 0.0.0.0
```

- On the PC: open **http://localhost:8000**.
- On your **phone** (same Wi-Fi): find the PC's address with `ipconfig` (IPv4, e.g. 192.168.1.23) and open **http://192.168.1.23:8000**.
  Windows may ask to allow Python on *private networks*: allow it. Try it upright and sideways, then **Add to Home Screen** for a full-screen app.
- Press **Ctrl+C** in the terminal to stop the server.

(Unity's *File → Build And Run* also works, on the PC only.)

### 2.4 Publish to GitHub Pages (free, your own URL)

5. Run:
   ```powershell
   powershell -ExecutionPolicy Bypass -File "C:\Users\karam\OneDrive\Desktop\web-game\tools\publish-web.ps1"
   ```
   It copies the build into a separate **gh-pages** branch and pushes it. **main stays source-only**: the 20–40 MB of generated files never
   enter its history. Add `-DryRun` to prepare the commit without pushing.
6. **First time only:** on GitHub → *lighthouse* → **Settings → Pages** → Source **Deploy from a branch** → Branch **gh-pages**, folder **/ (root)** → **Save**.
7. After about a minute: **https://karamkottish.github.io/lighthouse/**. Send it to your phone. Re-run step 5 after every new build.

### 2.5 Publish on itch.io (optional, a game-store page)

8. itch.io → *Upload new project* → Kind of project **HTML** → upload **`Builds/Lighthouse-Web.zip`** → tick **This file will be played in the browser**.
9. Embed options: size **1280 × 720**, tick **Mobile friendly** (orientation *Landscape*), **Fullscreen button**, and *Automatically start on page load* off
   (so the first click unlocks sound). Use the icon (`Assets/Generated/AppIcon.png`) as the cover. Save as *Draft*, check it, then *Public*.

### 2.6 Windows

10. **Lighthouse → Build · Windows PC (.exe)** → `Builds/Lighthouse-Windows.zip`. Unzip anywhere, run `Lighthouse.exe` (icon included).
    Windows SmartScreen may warn that the app is unrecognized (it isn't code-signed): *More info → Run anyway*.
11. Switch the editor back to Web: *File → Build Profiles → Web → Switch Profile*.

---

## 3. The maths, with numbers

### Formula 1: download size and time

**Math.** time = size × 8 / bandwidth (bytes → bits). Unity's WebAssembly and data files compress well with **gzip** (typically 3–4× smaller).
Normally the server tells the browser "this is gzip" (a `Content-Encoding` header), and the browser unpacks it for free. **GitHub Pages and itch.io
don't send that header for Unity's files**, so we enable **decompression fallback**: the loader unpacks the files in JavaScript instead.

**Worked example.** A 12 MB build: on 10 Mbit/s mobile data, 12 × 8 / 10 = **9.6 s**; on 50 Mbit/s Wi-Fi, **1.9 s**, plus about 1 s for unpacking and
starting. The second visit is nearly instant: **data caching** keeps the files in the browser (IndexedDB). With **hashed file names**
(`a3f9….wasm.gz`), every new build has new names, so nobody gets an old cached build after you publish.

### Formula 2: pixels are work (devicePixelRatio)

**Math.** The GPU shades every **device** pixel: **(CSS width × dpr) × (CSS height × dpr)**. The page caps phones at **dpr 2**.

**Worked example.** iPhone at 390 × 844 CSS px: at its native 3× that's 1170 × 2532 = **2.96 million** pixels per frame; at 2×, 780 × 1688 = **1.32 million**,
**56% fewer** ((9 − 4) / 9). At arm's length on a 6-inch screen you can't tell the difference, but the phone runs cooler and faster. Our UI is unaffected:
ResponsiveLayout works in logical pixels (docs/08).

### Formula 3: the frame budget

**Math.** At 60 FPS each frame has **1000 / 60 = 16.7 ms** for *everything*: scripts, physics, UI, rendering. At 30 FPS, 33.3 ms.

| Budget (style guide §7) | Lighthouse | How to check |
|---|---|---|
| Frame time ≤ 16.7 ms (mid laptop, Chrome) | F3 overlay | green number < 16.7 ms |
| Real-time lights ≤ 4 | moon + beam + 2 harbor lights | Frame Debugger |
| Triangles ≤ 80 k | ocean 32 k + ships + rocks | Game view → **Stats** |
| Draw calls ≤ 150 | | Stats → *Batches* / *SetPass calls* |
| Rain ≤ 1500 particles | 500–1400 by night; 500 on Low | |

If a phone shows red: MENU → **Graphics: Low** (simpler water and beam, no bloom or grain, less rain; docs/07 formula 6).

### Formula 4: a steady FPS number (exponential moving average)

**Math.** Raw frame times jitter, so the overlay shows **avg ← avg + (dt − avg)·(1 − e^(−dt / 0.5 s))** (the same smoothing as the beam and the ambience),
and **worst = max(dt, worst·e^(−dt / 1 s))**: it jumps up on a hitch and fades over ~1 s. The text refreshes 4× per second, so it doesn't create garbage every frame.

**Worked example.** Steady at 16.7 ms, then one 33 ms hitch: α = 1 − e^(−0.033 / 0.5) = 0.064 → avg rises by 0.064 × 16.6 = **1.1 ms** (to 17.8 ms) and
settles back within about a second, while **worst** shows **33 ms** and fades to 12 ms after 1 s (e^(−1) = 0.37). You see the hitch without the FPS number
flickering.

### Formula 5: versions

**1.0.0** = *major.minor.patch* (semantic versioning): fix a bug → 1.0.1; add a level → 1.1.0; change how saves work → 2.0.0. It's set in one place
(`ShipItMenu.Version`), shown on the title screen, and baked into the .exe and the web page.

---

## 4. Release checklist ✅

- [ ] Fresh start: MENU → Reset all progress → both tutorials run; finish Level 1 shift 1 and Level 2 night 1.
- [ ] Web build on the PC (Chrome **and** Edge or Firefox): the loader shows the icon and progress; sound starts after the first click; no page scrolling
      on wheel, Space or arrows; F3 shows ≥ 60 FPS on High.
- [ ] Web build on a phone (iPhone Safari and/or Android Chrome): upright and sideways; nothing under the notch; touch aim, focus slider, HORN; the
      "turn your phone" tip; *Add to Home Screen* opens full screen with the lighthouse icon.
- [ ] Windows zip on another folder or PC: icon on the .exe; full screen; Alt+Enter windowed; *Save & quit* works.
- [ ] `v1.0.0` on the title screen.
- [ ] GitHub Pages URL works from a phone on mobile data (not your Wi-Fi).
- [ ] Visual checklist (style guide) passes at 1920 × 1080, 1366 × 768 and a phone.

## 5. Common errors and fixes 🛠

| Symptom | Cause | Fix |
|---|---|---|
| Blank page, Console: "Unable to parse Build/… .gz" | Opened `index.html` as a file, or a server sent wrong headers without fallback | Serve over http (2.3); run *M10 · 1* (enables decompression fallback) and rebuild |
| Default Unity page (logo, footer) instead of ours | Template not copied or not selected | Copy again (WebGLTemplates); run *M10 · 1*; rebuild |
| GitHub Pages shows 404 | Pages not enabled, or wrong branch/folder | Settings → Pages → gh-pages / (root); wait a minute |
| GitHub Pages still shows the old build | Browser cache of `index.html` | Hard reload (Ctrl+F5); build files are hashed, so only index.html can be stale |
| publish-web.ps1: "No web build" | Built somewhere else | `-BuildDir "<folder with index.html>"` |
| No sound on iPhone | iOS silent switch, or no tap yet | Flip the ring/silent switch; tap once (browsers only start audio after a gesture) |
| Phone gets hot / low FPS | Too many pixels or effects | Graphics: Low; the page already caps dpr at 2 |
| Build fails: "IL2CPP" / "emscripten" errors | Web Build Support module missing or a path with special characters | Unity Hub → Installs → Add modules → **Web Build Support**; keep the project path as is |
| Windows: "Windows protected your PC" | Unsigned .exe (SmartScreen) | More info → Run anyway (signing needs a paid certificate) |
