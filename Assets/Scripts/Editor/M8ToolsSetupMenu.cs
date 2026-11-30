using Lighthouse.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using static Lighthouse.EditorTools.SetupUtil;

namespace Lighthouse.EditorTools
{
    /// <summary>
    /// One-click setup for docs/07-m8-keepers-tools.md. Rebuilds everything up to M7 (so the scene is current), then adds:
    /// the Foghorn (inside "Level 2 - Night Watch", with the M_Calm ring material), links the HUD to it and to the beam
    /// (HORN button, touch focus slider), and a "Settings" object (MENU button, pause/settings panel, QualityApplier)
    /// that is always active, on every screen.
    /// Menu: Lighthouse → M8 · Keeper's tools + settings.
    /// </summary>
    public static class M8ToolsSetupMenu
    {
        [MenuItem("Lighthouse/M8 · Keeper's tools + settings", priority = 120)]
        static void BuildMenu() => Build(askToSave: true);

        internal static FoghornController Build(bool askToSave)
        {
            var panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/LighthousePanelSettings.asset");
            var settingsUxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/Settings.uxml");
            if (panelSettings == null || settingsUxml == null)
            {
                EditorUtility.DisplayDialog("Lighthouse", "Assets/UI/Settings.uxml is missing. Run the copy script again.", "OK");
                return null;
            }

            StormDirector storm = M7StormSetupMenu.Build(askToSave);
            if (storm == null) return null;
            Scene scene = SceneManager.GetActiveScene();
            // includeInactive: true. The Level 2 setup leaves "Level 2 - Night Watch" switched OFF (levels start off until
            // picked on the title screen), and GetComponentInParent skips inactive objects by default, so it returned null.
            NightWatchDirector night = storm.GetComponentInParent<NightWatchDirector>(true);
            if (night == null)
            {
                Debug.LogError("[Lighthouse] Couldn't find the Night Watch Director above 'Storm'. Run the M7 menu, then this one again.");
                return null;
            }
            // A failed earlier run may have left a stray "Foghorn" at the scene root.
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == "Foghorn") Object.DestroyImmediate(root);

            // ---- 1. foghorn ring material: palette token calm, ×2.5 for a soft bloom --------------------------
            Material calm = LoadOrCreateMaterial("M_Calm", "Lighthouse/Glow");
            calm.SetColor("_BaseColor", Hex("#7FE3FF") * 2.5f);
            EditorUtility.SetDirty(calm);

            // ---- 2. the foghorn, at the lighthouse (world origin), inside Level 2 ------------------------------
            var hornGo = new GameObject("Foghorn");
            hornGo.transform.SetParent(night.transform, false);
            hornGo.transform.position = Vector3.zero;
            var horn = hornGo.AddComponent<FoghornController>();
            var hornSo = new SerializedObject(horn);
            hornSo.FindProperty("director").objectReferenceValue = night;
            hornSo.FindProperty("ringMaterial").objectReferenceValue = calm;
            hornSo.ApplyModifiedPropertiesWithoutUndo();

            // ---- 3. find the HUD, the beam and the rain ----------------------------------------------------------
            NightWatchUI hud = null;
            LighthouseBeam beam = null;
            ParticleSystem rain = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (hud == null) hud = root.GetComponentInChildren<NightWatchUI>(true);
                if (beam == null) beam = root.GetComponentInChildren<LighthouseBeam>(true);
                if (root.name == "Rain") rain = root.GetComponent<ParticleSystem>();
            }
            if (hud != null)
            {
                var hudSo = new SerializedObject(hud);
                hudSo.FindProperty("foghorn").objectReferenceValue = horn;
                hudSo.FindProperty("beam").objectReferenceValue = beam;
                hudSo.ApplyModifiedPropertiesWithoutUndo();
            }
            else Debug.LogWarning("[Lighthouse] Night Watch UI not found: the HORN button won't work.");

            // ---- 4. settings + pause menu, on every screen ------------------------------------------------------
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == "Settings") Object.DestroyImmediate(root);
            var settingsGo = new GameObject("Settings");
            var doc = settingsGo.AddComponent<UIDocument>();
            doc.panelSettings = panelSettings;
            doc.visualTreeAsset = settingsUxml;
            doc.sortingOrder = 20;                       // above the level HUDs (0) and the title screen (10)
            settingsGo.AddComponent<SettingsMenu>();
            var quality = settingsGo.AddComponent<QualityApplier>();
            settingsGo.AddComponent<PerformanceGovernor>();    // M11: frame rate per platform + adaptive resolution
            var qSo = new SerializedObject(quality);
            qSo.FindProperty("rain").objectReferenceValue = rain;
            qSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = hornGo;
            Debug.Log("[Lighthouse] M8 ready. Night Watch: Space = foghorn. Esc / MENU = settings and pause.");
            return horn;
        }
    }
}
