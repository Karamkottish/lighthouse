using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Lighthouse.EditorTools
{
    /// <summary>
    /// Desktop build: Lighthouse → Build · Windows PC (.exe). The same project, scene and code as the web version;
    /// Unity only swaps the player (Windows instead of WebGL) and uses the "PC" quality level (shadows, MSAA 4×).
    /// Note: building for Windows switches the editor's active platform. Switch back to Web with
    /// File → Build Profiles → Web Dev → Switch Profile.
    /// </summary>
    public static class BuildMenu
    {
        const string ScenePath = "Assets/Scenes/Bay.unity";
        const string OutputPath = "Builds/Windows/Lighthouse.exe";

        [MenuItem("Lighthouse/Build · Windows PC (.exe)", priority = 200)]
        static void BuildWindows()
        {
            if (!EditorUtility.DisplayDialog("Lighthouse: Windows build",
                    "This switches the editor to the Windows platform (a short reimport) and builds\n" + OutputPath +
                    "\n\nAfterwards, switch back to Web with File → Build Profiles → Web Dev → Switch Profile.",
                    "Build", "Cancel"))
                return;
            if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            ShipItMenu.PreparePlayer();                                         // M10: name, version, icon
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;   // borderless full screen; Alt+Enter toggles
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = OutputPath,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (!ShipItMenu.Report(report, "Windows")) return;

            // M10: one zip to share (Lighthouse.exe + its _Data folder + UnityPlayer.dll; "DoNotShip" debug files left out).
            long bytes = ShipItMenu.Zip("Builds/Windows", "Builds/Lighthouse-Windows.zip");
            Debug.Log($"[Lighthouse] Windows zip: Builds/Lighthouse-Windows.zip ({bytes / (1024f * 1024f):0.0} MB). Unzip anywhere and run Lighthouse.exe.");
            EditorUtility.RevealInFinder("Builds/Lighthouse-Windows.zip");
        }
    }
}
