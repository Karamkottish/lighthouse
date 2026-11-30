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
    /// One-click setup for docs/09-m9-sound-and-juice.md. Rebuilds everything up to "Tutorials + phone layout", then adds:
    /// "Audio" (AudioDirector: synthesized sounds + ambience, linked to both levels, the storm and the foghorn) and
    /// "Juice" (floating numbers + sparkles, with the M_Sparkle material). Makes sure the camera has an AudioListener.
    /// Menu: Lighthouse → M9 · Sound + juice.
    /// </summary>
    public static class M9SoundJuiceSetupMenu
    {
        [MenuItem("Lighthouse/M9 · Sound + juice (+ accessibility)", priority = 140)]
        static void BuildMenu() => Build(askToSave: true);

        internal static AudioDirector Build(bool askToSave)
        {
            var panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/LighthousePanelSettings.asset");
            var juiceUxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/Juice.uxml");
            if (panelSettings == null || juiceUxml == null)
            {
                EditorUtility.DisplayDialog("Lighthouse", "Assets/UI/Juice.uxml is missing. Run the copy script again.", "OK");
                return null;
            }

            TutorialRunner tutorial = TutorialAndPhoneSetupMenu.Build(askToSave);
            if (tutorial == null) return null;
            Scene scene = SceneManager.GetActiveScene();

            TimeOfDay timeOfDay = null;
            StormDirector storm = null;
            FoghornController foghorn = null;
            NightWatchDirector night = null;
            ClearanceDirector day = null;
            UIDocument settingsDoc = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "Audio" || root.name == "Juice") { Object.DestroyImmediate(root); continue; }
                if (timeOfDay == null) timeOfDay = root.GetComponentInChildren<TimeOfDay>(true);
                if (storm == null) storm = root.GetComponentInChildren<StormDirector>(true);
                if (foghorn == null) foghorn = root.GetComponentInChildren<FoghornController>(true);
                if (night == null) night = root.GetComponentInChildren<NightWatchDirector>(true);
                if (day == null) day = root.GetComponentInChildren<ClearanceDirector>(true);
                if (root.name == "Settings") settingsDoc = root.GetComponent<UIDocument>();
            }

            // ---- 1. audio: always active (sea by day, storm by night, clicks on the title screen) -----------------
            var audioGo = new GameObject("Audio");
            var audio = audioGo.AddComponent<AudioDirector>();
            var aSo = new SerializedObject(audio);
            aSo.FindProperty("timeOfDay").objectReferenceValue = timeOfDay;
            aSo.FindProperty("storm").objectReferenceValue = storm;
            aSo.FindProperty("foghorn").objectReferenceValue = foghorn;
            aSo.FindProperty("night").objectReferenceValue = night;
            aSo.FindProperty("day").objectReferenceValue = day;
            aSo.FindProperty("uiDocument").objectReferenceValue = settingsDoc;
            aSo.ApplyModifiedPropertiesWithoutUndo();

            Camera cam = Camera.main;
            if (cam != null && cam.GetComponent<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();

            // ---- 2. juice: floating numbers (UI layer above the HUDs) + sparkles --------------------------------------
            Material sparkle = ParticleMaterial("M_Sparkle", additive: true);
            var juiceGo = new GameObject("Juice");
            var doc = juiceGo.AddComponent<UIDocument>();
            doc.panelSettings = panelSettings;
            doc.visualTreeAsset = juiceUxml;
            doc.sortingOrder = 12;                    // above the HUDs (0) and title (10), below the tutorial (15) and menu (20)
            var juice = juiceGo.AddComponent<JuiceDirector>();
            var jSo = new SerializedObject(juice);
            jSo.FindProperty("night").objectReferenceValue = night;
            jSo.FindProperty("day").objectReferenceValue = day;
            jSo.FindProperty("viewCamera").objectReferenceValue = cam;
            jSo.FindProperty("sparkleMaterial").objectReferenceValue = sparkle;
            jSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = audioGo;
            Debug.Log("[Lighthouse] M9 ready: sound, juice and accessibility. Press Play and turn your speakers on.");
            return audio;
        }
    }
}
