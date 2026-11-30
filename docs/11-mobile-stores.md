# M11: Optimised for any device + Google Play and App Store ready

**The idea:** Lighthouse should run smoothly on anything, from a gaming PC to a five-year-old phone in a browser, and be ready to submit to
**Google Play** and the **Apple App Store**.

**New concepts:** feedback control with hysteresis, vsync and frame pacing, garbage collection, app lifecycles, code signing and key
management, Android App Bundles, adaptive icons, Apple's privacy manifest, store policies.

---

## 1. What's new

### Runs well everywhere

| What | Why |
|---|---|
| **PerformanceGovernor** (on *Settings*) | Phones run at **60 FPS** (Unity's mobile default is 30) and the screen doesn't dim mid-game; browsers follow the display; desktops use vsync. It measures the real frame time and **lowers the 3D render resolution** in steps (down to 60%) when a device can't keep up, raises it again when there's headroom, and as a last resort switches to **Low graphics** once and tells you. The UI always stays sharp. |
| **Battery saver** (MENU) | A steady 30 FPS: half the GPU work, cooler phone, longer battery. |
| **Smarter defaults** | Desktops start on High; phones start on Low unless they're clearly high-end (≥ 6 GB RAM, ≥ 8 cores, native app). |
| **No per-frame garbage** | The HUDs now rebuild text only when a number changes. |
| **Lighter ocean on Low** | 108 instead of 180 cells per side: **11.9k instead of 32.8k vertices**, the same waves. |
| **App lifecycle** | Going to the background (a call, the home button) saves at once and pauses the game. |
| **Android back button** | Opens and closes the pause menu (the Input System maps it to Esc). |
| **Vibration** (phones, MENU) | A buzz when a ship is wrecked. |
| **Quit buttons** | Only where allowed: Windows and Android. Not on iOS (Apple rejects apps with quit buttons) or the web. |
| **F12 / Shift+F12** (editor and development builds) | Saves a screenshot (1× / 2×) to `Screenshots/`, for store pages. |

### Store-ready

| What | Where |
|---|---|
| **Lighthouse → M11 · 1. Mobile player settings** | Bundle ID `io.github.karamkottish.lighthouse`, version 1.0.0 (build 1), IL2CPP, **ARM64**, **Android 8.0+**, target API = newest installed, **App Bundle**, Vulkan + GLES3, frame pacing, edge-to-edge, iOS 15+, rotation (landscape + portrait), fog-coloured splash, no Unity logo, Unity analytics **off**, *Mobile* quality by default on Android and iOS |
| **Icons for every store** | iOS: an **opaque** square (Apple rejects transparency); Android: legacy + **adaptive** layers (background and foreground); Windows/web: rounded. All painted by `Core/Branding/AppIcon.cs`. |
| **M11 · 2. Build Android App Bundle** | `Builds/Android/Lighthouse-1.0.0-1.aab`, signed with **your** upload key |
| **M11 · 3. Build test APK** | `Builds/Android/Lighthouse-test.apk` to install on your own phone |
| **M11 · 4. Export iOS Xcode project** | `Builds/iOS`, finished on a Mac |
| **Apple privacy manifest** | `Assets/Plugins/iOS/PrivacyInfo.xcprivacy`: no tracking, no data collected, UserDefaults reason CA92.1 |
| **Export compliance** | `ITSAppUsesNonExemptEncryption = NO`, added to Info.plist automatically |
| **Privacy policy** | `privacy.html`, published with the web build → `https://karamkottish.github.io/lighthouse/privacy.html` |
| **Store art and texts** | `store/`: Play icon 512, feature graphic 1024 × 500, iOS 1024 icon, adaptive layers, and `store/listing.md` (every text within its limit) |

## 2. Do it (project side)

1. Copy (now also copies `Assets/Plugins`):
   ```powershell
   powershell -ExecutionPolicy Bypass -File "C:\Users\karam\OneDrive\Desktop\web-game\tools\copy-to-unity.ps1" -UnityProject "C:\Dev\Lighthouse\My project (1)"
   ```
2. Wait for the compile, then **Lighthouse → M9 · Sound + juice**. It rebuilds the scene chain, which now adds **PerformanceGovernor** to *Settings*.
3. **Lighthouse → M11 · 1. Mobile player settings (Android + iOS).**
4. Try it in the editor: **F3** shows `res 100%`. MENU has the new Automatic quality, Battery saver and Vibration (phones only) options.
5. Install the modules: **Unity Hub → Installs → 6000.6.10f1 → ⚙ → Add modules**:
   - **Android Build Support** (tick **OpenJDK** and **Android SDK & NDK Tools**);
   - **iOS Build Support** (exports the Xcode project from Windows).

> **The Bundle ID can never change** once an app is on a store. `io.github.karamkottish.lighthouse` follows the rule "reverse domain you
> control" (your GitHub Pages domain). If you'd rather use a domain you own, change `MobileStoreMenu.BundleId` **before** the first upload.

---

## 3. Google Play

### 3.1 Test on your own Android phone first

1. Phone: *Settings → About phone →* tap **Build number** 7 times (developer mode) → *Developer options →* **USB debugging** on.
2. **Lighthouse → M11 · 3. Build test APK**, then *File → Build Profiles → Android →* **Build And Run** with the phone plugged in
   (or copy `Lighthouse-test.apk` to the phone and open it).

### 3.2 Your upload key (do this once, keep it forever)

Every Play release must be **signed**: a cryptographic signature that proves the update comes from you (formula 4).

1. *Edit → Project Settings → Player → Android tab → Publishing Settings →* **Keystore Manager → Keystore… → Create New → Anywhere…**
2. Save it **outside the project**, e.g. `Documents\lighthouse-upload.keystore`. Choose strong passwords, alias `upload`, validity 50 years.
3. **Back it up** (password manager plus a second copy). **Never commit it to git.**
4. Tick **Custom Keystore**, select it, type both passwords. Unity forgets the passwords when it restarts, on purpose. Retype them each session, or set
   the environment variables `LIGHTHOUSE_KEYSTORE_PASS` and `LIGHTHOUSE_KEYALIAS_PASS`.

With **Play App Signing** (the default), Google keeps the real app-signing key and your keystore is only the *upload* key. If you ever lose it, Google
support can reset it; you don't lose the app.

### 3.3 Build and upload

1. **Lighthouse → M11 · 2. Build Android App Bundle (Google Play)** → `Builds/Android/Lighthouse-1.0.0-1.aab`.
2. **Play Console** (play.google.com/console, a one-time $25 developer account) → **Create app** → name, default language, *Game*, *Free*.
3. **Set up your app** checklist (texts in `store/listing.md`):
   - **Privacy policy:** `https://karamkottish.github.io/lighthouse/privacy.html` (publish the web build first, docs/10).
   - **App access:** all functionality available without special access.
   - **Ads:** no ads.
   - **Content rating:** IARC questionnaire → *Everyone / PEGI 3* expected.
   - **Target audience:** 13+ (simplest).
   - **Data safety:** **no data collected or shared**.
   - **Store listing:** short and full description, icon `store/icon-512-square.png`, feature graphic `store/feature-graphic-1024x500.png`, 2–8 phone screenshots.
4. **Test and release → Testing → Internal testing → Create release →** upload the `.aab` → add yourself as a tester → install from the link.
5. **New personal developer accounts:** Google requires a **closed test with at least 12 testers for 14 days** before you can apply for
   production. Invite friends through *Closed testing*, keep it running two weeks, then **Apply for production**.
6. Every later upload: raise `MobileStoreMenu.BuildNumber` (2, 3…), and `ShipItMenu.Version` for visible changes (1.0.1, 1.1.0).

---

## 4. Apple App Store

### 4.1 What you need

- An **Apple Developer Program** membership ($99/year) at developer.apple.com.
- **A Mac with Xcode** for the final build, signing and upload. Apple allows no way around this. Options: your own or a borrowed Mac, a rented
  cloud Mac (e.g. MacinCloud), or a CI service with Mac machines (Unity Build Automation, Codemagic, GitHub Actions macOS runners).
- From Windows you can still do all the Unity work: **Lighthouse → M11 · 4. Export iOS Xcode project** → `Builds/iOS`.

### 4.2 On the Mac

1. Copy `Builds/iOS` to the Mac and open **Unity-iPhone.xcodeproj** in Xcode.
2. *Signing & Capabilities:* tick **Automatically manage signing**, pick your **Team** (or set `LIGHTHOUSE_APPLE_TEAM_ID` before exporting).
3. Test on your iPhone: plug it in, select it, **Run**.
4. **Product → Archive → Distribute App → App Store Connect → Upload.**

### 4.3 App Store Connect

1. appstoreconnect.apple.com → **My Apps → +** → New App: iOS, name *Lighthouse: Keeper of the Bay*, bundle ID `io.github.karamkottish.lighthouse`, SKU `lighthouse-1`.
2. Fill in subtitle, description, keywords, support/marketing URLs, category, age rating **4+**, **App Privacy → Data Not Collected**, privacy policy URL
   (all in `store/listing.md`).
3. Screenshots: **6.9" iPhone** and **13" iPad** (section 5).
4. Pick the uploaded build → **TestFlight** first (internal testers, no review) → then **Add for Review** → **Submit**.

**Why Apple won't bounce it:** no quit button on iOS; the privacy manifest declares the one "required reason" API we use (UserDefaults, reason
CA92.1); export compliance is answered in the build; the icon has no transparency; the app is a complete game with a tutorial; nothing needs a login.

---

## 5. Screenshots for the stores

| Store | Required size (pixels) | How |
|---|---|---|
| Google Play phone | 16:9 or 9:16, 1080 × 1920 or 1920 × 1080 recommended | Game view resolution 1920 × 1080 → **F12** |
| App Store 6.9" iPhone | 2868 × 1320 (landscape) | Game view 1434 × 660 → **Shift+F12** (2×) |
| App Store 13" iPad | 2752 × 2064 (landscape) | Game view 1376 × 1032 → **Shift+F12** |

Good shots: the title screen; a dossier open with a captain portrait; a night with the beam on a ship near rocks; lightning; the upgrade shop.
Turn **F3** off, and capture **after** the tutorial (or skip it) so no coach card covers the view.

---

## 6. The maths, with numbers

### Formula 1: adaptive resolution (a feedback loop with hysteresis)

**Math.** Frame cost ≈ CPU + GPU·s² (pixels grow with the **square** of the render scale s). With the smoothed frame time T̄ and budget B = 1/60 s:

```text
T̄ > 1.05·B for 2 s  →  s ← max(0.6, s − 0.10)        (then wait 1.5 s for the average to show the effect)
T̄ < 0.75·B for 6 s  →  s ← min(1.0, s + 0.05)
between the two      →  change nothing              (the dead band)
still slow at s = 0.6 →  Graphics: Low, once
```

Down fast and up slow, with a gap in between: that's **hysteresis**, like a thermostat. Without it the scale would bounce between two values every
second, which you'd see as flickering sharpness.

**Simulated** (90 s each, the same loop as the code):

| Device model (CPU + GPU ms at full res) | Result |
|---|---|
| Fast laptop (4 + 7) | stays at **100%**, 60 FPS, 0 changes |
| Mid phone (6 + 16) | **90% → 80%** within 11 s, then **59–60 FPS**, no oscillation |
| Old phone (9 + 30) | steps down to **60%**, then **Low graphics** at 21 s → **60 FPS** |
| Very old phone (14 + 40) | **60% + Low** → ~44 FPS: turn on **Battery saver** for a steady 30 |

**Worked example.** At 80%, pixels = 0.8² = **64%** of full resolution, so the mid phone's GPU time drops from 16 to 10.2 ms: 6 + 10.2 = 16.2 ms < 16.7 ✓.

### Formula 2: why 1.05 and not 1.15 (vsync)

A phone shows a new image only at screen refreshes, every 16.7 ms. A frame that takes 19 ms misses one and waits for the next (33.3 ms). Frames then
alternate 16.7, 33.3, 16.7… and look **juddery** even though the average says "53 FPS". So the governor reacts as soon as the average is 5% over budget.
The first version used 15% and left the mid phone stuck at 53 FPS; the simulation caught it.

### Formula 3: Android adaptive icons

**Math.** An adaptive icon is 108 × 108 dp, but launchers mask it to shapes inside the central **66 × 66 dp**: 66/108 = **61%**. Anything outside can be
cut off. So the foreground layer is drawn at 61% × 0.95 = **58%** of its size, centred, and the background is full-bleed.

### Formula 4: signing (public-key cryptography, in one paragraph)

Your keystore holds a **private key** (secret) and its **public key**. Signing computes a value from the app bundle *and* the private key; anyone with the
public key can check it, but nobody can produce it without the private key. That's how Google knows an update really comes from you. **Never put the
keystore or its passwords in git.** Anyone holding them could publish "updates" as you.

### Formula 5: garbage, and why per-frame strings matter

Every `$"…"` creates a new string. The Night Watch HUD built **4 per frame**: at 60 FPS that's 240 strings (≈ 15 KB) per second for the garbage collector to
clean. On a phone, collections show up as hitches. Now strings are built **only when a number changes**, a few per minute. (Unity 6's incremental GC
spreads the work, but no garbage beats fast garbage.)

### Formula 6: ocean vertices

Vertices = (cells + 1)². High: 181² = **32,761**. Low: 109² = **11,881** (−64%). Waves look the same because the shader and `HeightAt` compute them from
position, not from the mesh. Only the silhouette of distant crests is slightly coarser.

---

## 7. Device matrix: what to expect

| Device | Graphics at first launch | Typical result |
|---|---|---|
| Gaming / recent laptop, desktop browser or .exe | High | 60 FPS at 100% (or more with vsync off) |
| Older laptop, integrated GPU | High → governor | 80–100% resolution, 60 FPS |
| Recent phone (native app) | High if ≥ 6 GB and 8 cores, else Low | 60 FPS |
| Mid phone in a browser | Low | 60 FPS at 80–100% |
| Old phone / tablet | Low → governor | 60% resolution; 30–45 FPS, or a steady 30 with Battery saver |

The layout (docs/08) adapts to every screen size and the safe area (notches, cut-outs, gesture bars) on all of them.

## 8. Checklists ✅

**Google Play:** module installed · `M11 · 1` run · keystore created **and backed up** · `.aab` built · internal test installs and plays · privacy policy URL
live · Data safety = no data · content rating done · listing + icon + feature graphic + screenshots · closed test 12 testers / 14 days (new accounts) ·
version code raised for every upload.

**App Store:** developer account · Mac with Xcode · Xcode project exported · team set · runs on an iPhone · archive uploaded · TestFlight played · App Privacy =
Data Not Collected · 4+ · screenshots 6.9" + 13" · submitted.

**Both:** play both tutorials from a fresh install · rotate the phone mid-game · background the app and return (pause menu) · Battery saver on/off ·
Graphics Low/High · captions · reduce motion.

## 9. Common errors and fixes 🛠

| Symptom | Cause | Fix |
|---|---|---|
| "This Unity install can't build for Android/iOS" | Module missing | Unity Hub → Add modules (section 2) |
| Play: "You uploaded an APK or Android App Bundle that was signed in debug mode" | No custom keystore | Section 3.2, then rebuild |
| Play: "Version code 1 has already been used" | Same build number | `MobileStoreMenu.BuildNumber` + 1 |
| Play: "Your app currently targets API level X…" | Old Android SDK in Unity | Unity Hub → re-add Android SDK, or update; target is set to *Automatic (highest installed)* |
| Play rejects for missing privacy policy | Web build not published, or wrong URL | Publish (docs/10), check `…/lighthouse/privacy.html` opens |
| Xcode: "Signing requires a development team" | Team not chosen | Signing & Capabilities → Team |
| App Store: "ITMS-91053: Missing API declaration" | Privacy manifest missing | Make sure `Assets/Plugins/iOS/PrivacyInfo.xcprivacy` was copied (copy script) before exporting |
| App Store: icon rejected (alpha channel) | Wrong icon | Re-run `M11 · 1` (it sets the opaque square icon for iOS) |
| Android icon looks small or cut | Adaptive layers not applied | Switch the editor to Android (Build Profiles), run `M11 · 1` again: the adaptive part compiles only then |
| Game blurry on a weak phone | Governor lowered the resolution | Expected; Graphics Low gives more sharpness back, or turn Automatic quality off |
| 30 FPS on a phone | Battery saver on | MENU → Battery saver off |
