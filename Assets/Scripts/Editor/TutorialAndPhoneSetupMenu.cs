using Lighthouse.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Lighthouse.EditorTools
{
    /// <summary>
    /// One-click setup for docs/08-tutorials-and-phones.md. Rebuilds everything up to M8, then adds:
    /// the "Tutorial" object (coach card + TutorialRunner, linked to both levels), ResponsiveLayout on "Settings"
    /// (breakpoints, UI scale, safe area) and CameraFit on the main camera (keeps the bay in view on any screen shape).
    /// Menu: Lighthouse → Tutorials + phone layout.
    /// </summary>
    public static class TutorialAndPhoneSetupMenu
    {
        [MenuItem("Lighthouse/Tutorials + phone layout (sm · md · lg · xl)", priority = 130)]
        static void BuildMenu() => Build(askToSave: true);

        internal static TutorialRunner Build(bool askToSave)
        {
            var panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/LighthousePanelSettings.asset");
            var tutorialUxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/Tutorial.uxml");
            if (panelSettings == null || tutorialUxml == null)
            {
                EditorUtility.DisplayDialog("Lighthouse", "Assets/UI/Tutorial.uxml is missing. Run the copy script again.", "OK");
                return null;
            }

            FoghornController horn = M8ToolsSetupMenu.Build(askToSave);
            if (horn == null) return null;
            Scene scene = SceneManager.GetActiveScene();

            ClearanceDirector level1 = null;
            ClearanceUI level1Ui = null;
            NightWatchDirector level2 = null;
            LighthouseBeam beam = null;
            GameObject settings = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "Tutorial") { Object.DestroyImmediate(root); continue; }
                if (root.name == "Settings") settings = root;
                if (level1 == null) level1 = root.GetComponentInChildren<ClearanceDirector>(true);
                if (level1Ui == null) level1Ui = root.GetComponentInChildren<ClearanceUI>(true);
                if (level2 == null) level2 = root.GetComponentInChildren<NightWatchDirector>(true);
                if (beam == null) beam = root.GetComponentInChildren<LighthouseBeam>(true);
            }

            // ---- 1. the tutorial: above the level HUDs (0) and the title (10), below the settings menu (20) -----
            var tutorialGo = new GameObject("Tutorial");
            var doc = tutorialGo.AddComponent<UIDocument>();
            doc.panelSettings = panelSettings;
            doc.visualTreeAsset = tutorialUxml;
            doc.sortingOrder = 15;
            var runner = tutorialGo.AddComponent<TutorialRunner>();
            var so = new SerializedObject(runner);
            so.FindProperty("level1").objectReferenceValue = level1;
            so.FindProperty("level1Ui").objectReferenceValue = level1Ui;
            so.FindProperty("level2").objectReferenceValue = level2;
            so.FindProperty("beam").objectReferenceValue = beam;
            so.FindProperty("foghorn").objectReferenceValue = horn;
            so.FindProperty("viewCamera").objectReferenceValue = Camera.main;
            so.ApplyModifiedPropertiesWithoutUndo();

            // ---- 2. responsive layout lives on the always-on Settings object ---------------------------------------
            if (settings != null)
            {
                // (No "??" with Unity objects: a destroyed object compares equal to null but isn't C#-null.)
                var layout = settings.GetComponent<ResponsiveLayout>();
                if (layout == null) layout = settings.AddComponent<ResponsiveLayout>();
                var lSo = new SerializedObject(layout);
                lSo.FindProperty("panelSettings").objectReferenceValue = panelSettings;
                lSo.ApplyModifiedPropertiesWithoutUndo();
            }
            else Debug.LogWarning("[Lighthouse] No 'Settings' object: the phone layout won't apply. Run the M8 menu first.");

            // ---- 3. the camera keeps the bay in view on narrow screens -----------------------------------------------
            Camera cam = Camera.main;
            if (cam != null && cam.GetComponent<CameraFit>() == null) cam.gameObject.AddComponent<CameraFit>();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = tutorialGo;
            Debug.Log("[Lighthouse] Tutorials + phone layout ready. Try the Game view at 390×844 (phone), 844×390 and 1920×1080.");
            return runner;
        }
    }
}
