using System;
using System.IO;
using Lighthouse.Core;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Lighthouse.EditorTools
{
    /// <summary>
    /// M11 "Store ready" (docs/11-mobile-stores.md): Google Play (Android App Bundle) and the App Store (iOS, via Xcode on a Mac).
    ///   1. Mobile player settings: identifiers, versions, IL2CPP + ARM64, Android API levels, orientation, safe area,
    ///      splash colour, every icon format (iOS: opaque; Android: legacy + adaptive layers), Mobile quality by default.
    ///   2. Android App Bundle (.aab) for Google Play, signed with YOUR upload key (never stored in the project).
    ///   3. A test APK to install on your own phone.
    ///   4. iOS: export the Xcode project (Apple requires a Mac with Xcode to build, sign and upload).
    /// Android and iOS need Unity Hub → Installs → Add modules → "Android Build Support" / "iOS Build Support".
    /// </summary>
    public static class MobileStoreMenu
    {
        /// <summary>
        /// Reverse-DNS of a domain you control (your GitHub Pages site), so it's unique worldwide.
        /// It can NEVER change after the first upload to a store: decide before publishing.
        /// </summary>
        public const string BundleId = "io.github.karamkottish.lighthouse";
        /// <summary>Store build number: +1 for EVERY upload (stores reject a repeated number). Version name stays ShipItMenu.Version.</summary>
        public const int BuildNumber = 1;

        const string SquareIconPath = "Assets/Generated/AppIcon-Square.png";
        const string AdaptiveBackgroundPath = "Assets/Generated/AppIcon-AdaptiveBackground.png";
        const string AdaptiveForegroundPath = "Assets/Generated/AppIcon-AdaptiveForeground.png";

        [MenuItem("Lighthouse/M11 · 1. Mobile player settings (Android + iOS)", priority = 160)]
        public static void Prepare()
        {
            ShipItMenu.PreparePlayer();                    // name, version, rounded icon, web settings

            // ---- identity and versions ----
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, BundleId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, BundleId);
            PlayerSettings.Android.bundleVersionCode = BuildNumber;
            PlayerSettings.iOS.buildNumber = BuildNumber.ToString();

            // ---- Android (Google Play requirements: 64-bit, recent target API, App Bundle) ----
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;      // Android 8.0+: ~97% of active devices
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto; // the newest installed SDK (Play's yearly rule)
            PlayerSettings.Android.optimizedFramePacing = true;                               // Swappy: even frame times, less judder
            PlayerSettings.Android.renderOutsideSafeArea = true;                              // draw edge to edge; ResponsiveLayout pads the UI
            EditorUserBuildSettings.buildAppBundle = true;                                    // .aab: Play's required format
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, true);              // Vulkan, with OpenGL ES 3 fallback

            // ---- iOS ----
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.iOS.requiresFullScreen = true;     // no iPad Split View: avoids Apple's "all four orientations" rule
            PlayerSettings.iOS.deferSystemGesturesMode = UnityEngine.iOS.SystemGestureDeferMode.All;   // a swipe at the edge is a game swipe first
            PlayerSettings.iOS.appleEnableAutomaticSigning = true;
            string team = Environment.GetEnvironmentVariable("LIGHTHOUSE_APPLE_TEAM_ID");
            if (!string.IsNullOrEmpty(team)) PlayerSettings.iOS.appleDeveloperTeamID = team;
            PlayerSettings.statusBarHidden = true;

            // ---- orientation: the UI is responsive (docs/08), landscape is best, portrait works ----
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            // ---- privacy: nothing leaves the device (store forms say "no data collected", so make it true) ----
            UnityEditor.Analytics.AnalyticsSettings.enabled = false;
            UnityEditor.Analytics.PerformanceReportingSettings.enabled = false;

            // ---- splash: the fog colour, so the app opens straight into the night ----
            PlayerSettings.SplashScreen.backgroundColor = new Color32(0x0B, 0x15, 0x26, 0xFF);
            PlayerSettings.SplashScreen.showUnityLogo = false;   // allowed from Unity 6 on every plan

            // ---- icons ----
            Texture2D square = ShipItMenu.SaveIcon(SquareIconPath, AppIcon.Paint(1024, IconStyle.Square), 1024);
            FillIcons(NamedBuildTarget.iOS, IconKind.Application, square);       // Apple rejects icons with transparency
            FillIcons(NamedBuildTarget.Android, IconKind.Application, AssetDatabase.LoadAssetAtPath<Texture2D>(ShipItMenu.IconPath));
            Texture2D background = ShipItMenu.SaveIcon(AdaptiveBackgroundPath, AppIcon.Paint(432, IconStyle.AdaptiveBackground), 432);
            Texture2D foreground = ShipItMenu.SaveIcon(AdaptiveForegroundPath, AppIcon.Paint(432, IconStyle.AdaptiveForeground), 432);
            SetAndroidAdaptiveIcons(background, foreground);

            // ---- quality: phones start on the "Mobile" level (no shadows, Forward, MSAA 2×) ----
            int mobile = Array.IndexOf(QualitySettings.names, "Mobile");
            if (mobile >= 0)
            {
                SetPlatformDefaultQuality("Android", mobile);
                SetPlatformDefaultQuality("iPhone", mobile);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[Lighthouse] Mobile settings ready: {BundleId}, v{ShipItMenu.Version} ({BuildNumber}), Android 8.0+ ARM64 App Bundle, iOS 15+, icons for both stores.");
        }

        // ------------------------------------------------------------------ builds

        [MenuItem("Lighthouse/M11 · 2. Build Android App Bundle (Google Play)", priority = 161)]
        static void BuildAndroidBundle()
        {
            if (!RequireModule(BuildTargetGroup.Android, BuildTarget.Android, "Android Build Support (with OpenJDK and Android SDK & NDK Tools)")) return;
            Prepare();
            if (!EnsureReleaseSigning()) return;
            EditorUserBuildSettings.buildAppBundle = true;
            string path = $"Builds/Android/Lighthouse-{ShipItMenu.Version}-{BuildNumber}.aab";
            if (Build(BuildTarget.Android, BuildTargetGroup.Android, path, "Android App Bundle"))
                EditorUtility.DisplayDialog("Lighthouse", $"Built {path}.\n\nUpload it in Play Console → Test and release → Internal testing → Create release (docs/11, section 3).", "OK");
        }

        [MenuItem("Lighthouse/M11 · 3. Build test APK (install on your phone)", priority = 162)]
        static void BuildTestApk()
        {
            if (!RequireModule(BuildTargetGroup.Android, BuildTarget.Android, "Android Build Support")) return;
            Prepare();
            bool bundle = EditorUserBuildSettings.buildAppBundle;
            EditorUserBuildSettings.buildAppBundle = false;    // an .apk installs directly (USB or file); stores want .aab
            try
            {
                Build(BuildTarget.Android, BuildTargetGroup.Android, "Builds/Android/Lighthouse-test.apk", "Test APK");
            }
            finally
            {
                EditorUserBuildSettings.buildAppBundle = bundle;
            }
        }

        [MenuItem("Lighthouse/M11 · 4. Export iOS Xcode project (finish on a Mac)", priority = 163)]
        static void ExportIos()
        {
            if (!RequireModule(BuildTargetGroup.iOS, BuildTarget.iOS, "iOS Build Support")) return;
            Prepare();
            if (Build(BuildTarget.iOS, BuildTargetGroup.iOS, "Builds/iOS", "iOS Xcode project"))
                EditorUtility.DisplayDialog("Lighthouse", "Exported Builds/iOS (an Xcode project).\n\nCopy it to a Mac, open Unity-iPhone.xcodeproj, pick your team, then Product → Archive → Distribute App (docs/11, section 4).", "OK");
        }

        static bool Build(BuildTarget target, BuildTargetGroup group, string path, string label)
        {
            if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ShipItMenu.ScenePath },
                locationPathName = path,
                target = target,
                targetGroup = group,
                options = BuildOptions.None,
            };
            bool ok = ShipItMenu.Report(BuildPipeline.BuildPlayer(options), label);
            if (ok) EditorUtility.RevealInFinder(path);
            return ok;
        }

        static bool RequireModule(BuildTargetGroup group, BuildTarget target, string module)
        {
            if (BuildPipeline.IsBuildTargetSupported(group, target)) return true;
            EditorUtility.DisplayDialog("Lighthouse", $"This Unity install can't build for {target} yet.\n\nUnity Hub → Installs → (6000.6.10f1) ⚙ → Add modules → {module}.", "OK");
            return false;
        }

        /// <summary>
        /// Formula 4 (docs/11): Google Play needs every release signed with your UPLOAD key. The keystore and its passwords
        /// must never be in git. Unity also forgets the passwords when it restarts, on purpose. You can type them in
        /// Player Settings → Publishing Settings each session, or set LIGHTHOUSE_KEYSTORE_PASS / LIGHTHOUSE_KEYALIAS_PASS.
        /// </summary>
        static bool EnsureReleaseSigning()
        {
            if (!PlayerSettings.Android.useCustomKeystore || string.IsNullOrEmpty(PlayerSettings.Android.keystoreName))
            {
                EditorUtility.DisplayDialog("Lighthouse: signing",
                    "Google Play needs the app signed with your own upload key.\n\n" +
                    "Edit → Project Settings → Player → Android tab → Publishing Settings → Keystore Manager → Create New → Anywhere…\n" +
                    "Save it OUTSIDE the project (e.g. Documents\\lighthouse-upload.keystore), back it up, never commit it.\n\n" +
                    "Then tick 'Custom Keystore', pick it, and build again. (docs/11, section 3.2)", "OK");
                return false;
            }
            string storePass = Environment.GetEnvironmentVariable("LIGHTHOUSE_KEYSTORE_PASS");
            string aliasPass = Environment.GetEnvironmentVariable("LIGHTHOUSE_KEYALIAS_PASS");
            if (string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) && !string.IsNullOrEmpty(storePass)) PlayerSettings.Android.keystorePass = storePass;
            if (string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass) && !string.IsNullOrEmpty(aliasPass)) PlayerSettings.Android.keyaliasPass = aliasPass;
            if (string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) || string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass))
            {
                EditorUtility.DisplayDialog("Lighthouse: signing",
                    "Type the keystore and key passwords in Player Settings → Android → Publishing Settings (Unity forgets them when it restarts), then build again.", "OK");
                return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ helpers

        static void FillIcons(NamedBuildTarget target, IconKind kind, Texture2D icon)
        {
            if (icon == null) return;
            int count = PlayerSettings.GetIconSizes(target, kind).Length;
            if (count == 0) return;
            var icons = new Texture2D[count];
            for (int i = 0; i < count; i++) icons[i] = icon;   // Unity scales the 1024 px source to each size
            PlayerSettings.SetIcons(target, icons, kind);
        }

        /// <summary>Android 8+ adaptive icons: two layers the launcher masks into its own shape (circle, squircle…) and animates.</summary>
        static void SetAndroidAdaptiveIcons(Texture2D background, Texture2D foreground)
        {
#if UNITY_ANDROID
            PlatformIconKind kind = UnityEditor.Android.AndroidPlatformIconKind.Adaptive;   // PlatformIconKind lives in UnityEditor
            PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
            foreach (PlatformIcon icon in icons) icon.SetTextures(background, foreground);   // layer 0 = back, 1 = front
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
#else
            // Compiled only when the active platform is Android (the Android module provides AndroidPlatformIconKind).
            Debug.Log("[Lighthouse] Adaptive icon layers are saved in Assets/Generated; they're applied when the editor is switched to Android.");
#endif
        }

        /// <summary>Quality Settings → the default level per platform (the green check marks), set through the serialized asset.</summary>
        static void SetPlatformDefaultQuality(string platform, int level)
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
            if (assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            SerializedProperty map = so.FindProperty("m_PerPlatformDefaultQuality");
            if (map == null) return;
            for (int i = 0; i < map.arraySize; i++)
            {
                SerializedProperty entry = map.GetArrayElementAtIndex(i);
                if (entry.FindPropertyRelative("first").stringValue == platform)
                    entry.FindPropertyRelative("second").intValue = level;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
