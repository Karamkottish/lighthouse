using System.IO;
using System.IO.Compression;
using Lighthouse.Core;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Lighthouse.EditorTools
{
    /// <summary>
    /// M10 "Ship it" (docs/10-m10-ship-it.md). Two steps:
    ///   1. Player settings + icon: product name, version, the procedural app icon (Core.AppIcon → PNG), and the web
    ///      settings: our "Lighthouse" page template, gzip + decompression fallback (works on GitHub Pages and itch.io), hashed file names.
    ///   2. Build for the web: Builds/Web, plus Builds/Lighthouse-Web.zip (index.html at the zip root, ready for itch.io).
    /// The Windows build (BuildMenu) also uses step 1 and zips itself.
    /// </summary>
    public static class ShipItMenu
    {
        public const string ScenePath = "Assets/Scenes/Bay.unity";
        public const string Version = "1.0.0";
        const string WebOutput = "Builds/Web";
        const string WebZip = "Builds/Lighthouse-Web.zip";
        public const string IconPath = "Assets/Generated/AppIcon.png";

        [MenuItem("Lighthouse/M10 · 1. Player settings + icon", priority = 150)]
        public static void PreparePlayer()
        {
            PlayerSettings.productName = "Lighthouse";
            PlayerSettings.companyName = "Lighthouse Keeper";
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.runInBackground = false;            // a hidden browser tab or minimised window pauses the game
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            // ---- the icon: painted by Core.AppIcon (signed distance functions), saved as a PNG asset ----
            Texture2D icon = SaveIcon(IconPath, AppIcon.Paint(1024), 1024);
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);   // default icon for every platform

            // ---- web settings ----
            PlayerSettings.WebGL.template = "PROJECT:Lighthouse";                 // Assets/WebGLTemplates/Lighthouse
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;                    // formula 1: no server headers needed
            PlayerSettings.WebGL.dataCaching = true;                               // second visit loads from the browser cache
            PlayerSettings.WebGL.nameFilesAsHashes = true;                         // new build = new names = no stale cache
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;

            AssetDatabase.SaveAssets();
            Debug.Log($"[Lighthouse] Player settings ready: Lighthouse v{Version}, icon {IconPath}, web template 'Lighthouse', gzip + fallback.");
        }

        [MenuItem("Lighthouse/M10 · 2. Build for the web (+ zip)", priority = 151)]
        static void BuildWeb()
        {
            bool needsSwitch = EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL;
            if (!EditorUtility.DisplayDialog("Lighthouse: web build",
                    (needsSwitch ? "The editor will switch to the Web platform first (a reimport).\n\n" : "") +
                    $"Builds {WebOutput} and {WebZip}. The first web build takes several minutes (IL2CPP → WebAssembly).",
                    "Build", "Cancel"))
                return;
            if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            PreparePlayer();
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = WebOutput,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (!Report(report, "Web")) return;

            long zipBytes = Zip(WebOutput, WebZip);
            Debug.Log($"[Lighthouse] Web zip for itch.io: {WebZip} ({zipBytes / (1024f * 1024f):0.0} MB). " +
                      "Test locally: docs/10, section 2. Publish to GitHub Pages: tools/publish-web.ps1.");
            EditorUtility.RevealInFinder(WebZip);
        }

        /// <summary>Writes painted RGBA pixels (Core.AppIcon) to a PNG asset and imports it as an uncompressed-looking icon texture.</summary>
        public static Texture2D SaveIcon(string path, float[] rgba, int size)
        {
            SetupUtil.EnsureFolder("Assets", "Generated");
            var colors = new Color[size * size];
            for (int i = 0; i < colors.Length; i++) colors[i] = new Color(rgba[i * 4], rgba[i * 4 + 1], rgba[i * 4 + 2], rgba[i * 4 + 3]);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels(colors);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Logs the result of a build. Returns true on success.</summary>
        public static bool Report(BuildReport report, string label)
        {
            BuildSummary s = report.summary;
            if (s.result == BuildResult.Succeeded)
            {
                Debug.Log($"[Lighthouse] {label} build OK: {s.outputPath} · {s.totalSize / (1024f * 1024f):0.0} MB · {s.totalTime.TotalSeconds:0} s");
                return true;
            }
            Debug.LogError($"[Lighthouse] {label} build {s.result}: {s.totalErrors} error(s). See the Console above.");
            return false;
        }

        /// <summary>
        /// Zips a folder's CONTENTS (no top-level folder, so index.html / Lighthouse.exe sit at the zip root), skipping
        /// Unity's "DoNotShip" debug folders. Returns the zip size in bytes.
        /// </summary>
        public static long Zip(string folder, string zipPath)
        {
            if (File.Exists(zipPath)) File.Delete(zipPath);
            string root = Path.GetFullPath(folder);
            using (ZipArchive zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                {
                    if (file.Contains("DoNotShip")) continue;
                    string entry = file.Substring(root.Length + 1).Replace('\\', '/');
                    zip.CreateEntryFromFile(file, entry, System.IO.Compression.CompressionLevel.Optimal);
                }
            }
            return new FileInfo(zipPath).Length;
        }
    }
}
