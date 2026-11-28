using Lighthouse.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Lighthouse.EditorTools
{
    /// <summary>
    /// One-click setup for docs/05-level-2-night-watch.md. Rebuilds Level 1 + the shop (so everything is current),
    /// then adds Level 2 (NightWatchDirector, RockField, Night Watch UI with its own shop), marks the island as a
    /// wreck hazard, and adds the title/level-select screen that switches between Day (Level 1) and Night (Level 2).
    /// Menu: Lighthouse → Level 2 · Night Watch (+ level select).
    /// </summary>
    public static class Level2SetupMenu
    {
        const string ScenePath = "Assets/Scenes/Bay.unity";

        [MenuItem("Lighthouse/Level 2 · Night Watch (+ level select)", priority = 100)]
        static void BuildMenu() => Build(askToSave: true);

        /// <summary>Builds Level 1 + shop + Level 2 + level select. Returns the Level 2 director (null if cancelled). Used by M7.</summary>
        internal static NightWatchDirector Build(bool askToSave)
        {
            if (askToSave && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return null;
            ClearanceDirector level1 = UpgradeSetupMenu.Build(askToSave: false);
            if (level1 == null) return null;
            Scene scene = SceneManager.GetActiveScene();

            var panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/LighthousePanelSettings.asset");
            var nightUxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/NightWatch.uxml");
            var selectUxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/LevelSelect.uxml");
            var shopUxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/UpgradeShop.uxml");
            if (panelSettings == null || nightUxml == null || selectUxml == null || shopUxml == null)
            {
                EditorUtility.DisplayDialog("Lighthouse", "Some Assets/UI files are missing. Run the copy script again.", "OK");
                return null;
            }

            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == "Level 2 - Night Watch" || root.name == "Night Watch UI" || root.name == "Level Select")
                    Object.DestroyImmediate(root);

            // ---- the island (and its boulders) wreck ships too ------------------------------------------
            GameObject clearanceUi = null, buoys = null;
            HarborMouth harbor = null;
            LighthouseBeam beam = null;
            BaseUpgradeVisuals visuals = null;
            TimeOfDay timeOfDay = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "Clearance UI") clearanceUi = root;
                if (root.name == "Inspection Buoys") buoys = root;
                if (harbor == null) harbor = root.GetComponentInChildren<HarborMouth>(true);
                if (beam == null) beam = root.GetComponentInChildren<LighthouseBeam>(true);
                if (visuals == null) visuals = root.GetComponentInChildren<BaseUpgradeVisuals>(true);
                if (timeOfDay == null) timeOfDay = root.GetComponentInChildren<TimeOfDay>(true);
                if (root.name != "Lighthouse") continue;
                foreach (string hazard in new[] { "Island", "BoulderA", "BoulderB" })
                {
                    Transform t = root.transform.Find(hazard);
                    if (t != null && t.GetComponent<WreckHazard>() == null) t.gameObject.AddComponent<WreckHazard>();
                }
            }

            // ---- Level 2 director + rock field ---------------------------------------------------------
            var level2 = new GameObject("Level 2 - Night Watch");
            var rockField = new GameObject("Rock Field").AddComponent<RockField>();
            rockField.transform.SetParent(level2.transform, false);
            var director = level2.AddComponent<NightWatchDirector>();
            var so = new SerializedObject(director);
            so.FindProperty("shipPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Ship.prefab").GetComponent<ShipController>();
            so.FindProperty("harbor").objectReferenceValue = harbor;
            so.FindProperty("shipMaterials").objectReferenceValue = level1.GetComponent<ShipMaterialSet>();
            so.FindProperty("beam").objectReferenceValue = beam;
            so.FindProperty("rockField").objectReferenceValue = rockField;
            so.FindProperty("baseVisuals").objectReferenceValue = visuals;
            so.FindProperty("debrisMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/M_Rain.mat");
            so.ApplyModifiedPropertiesWithoutUndo();

            // ---- Level 2 UI (+ its own copy of the shop) -------------------------------------------------
            var nightUi = new GameObject("Night Watch UI");
            var doc = nightUi.AddComponent<UIDocument>();
            doc.panelSettings = panelSettings;
            doc.visualTreeAsset = nightUxml;
            var ui = nightUi.AddComponent<NightWatchUI>();
            var uiSo = new SerializedObject(ui);
            uiSo.FindProperty("director").objectReferenceValue = director;
            uiSo.FindProperty("viewCamera").objectReferenceValue = Camera.main;
            uiSo.ApplyModifiedPropertiesWithoutUndo();
            var shop = nightUi.AddComponent<UpgradeShopUI>();
            var shopSo = new SerializedObject(shop);
            shopSo.FindProperty("backendBehaviour").objectReferenceValue = director;
            shopSo.FindProperty("shopTemplate").objectReferenceValue = shopUxml;
            shopSo.ApplyModifiedPropertiesWithoutUndo();

            // ---- title + level select ---------------------------------------------------------------------
            var selectGo = new GameObject("Level Select");
            var selectDoc = selectGo.AddComponent<UIDocument>();
            selectDoc.panelSettings = panelSettings;
            selectDoc.visualTreeAsset = selectUxml;
            selectDoc.sortingOrder = 10;   // on top of the level UIs
            var manager = selectGo.AddComponent<LevelManager>();
            var mSo = new SerializedObject(manager);
            SetArray(mSo.FindProperty("level1Objects"), level1.gameObject, clearanceUi, buoys);
            SetArray(mSo.FindProperty("level2Objects"), level2, nightUi);
            mSo.FindProperty("timeOfDay").objectReferenceValue = timeOfDay;
            mSo.ApplyModifiedPropertiesWithoutUndo();

            // Levels start switched OFF in the scene: nothing runs until the player picks one.
            foreach (GameObject go in new[] { level1.gameObject, clearanceUi, buoys, level2, nightUi })
                if (go != null) go.SetActive(false);

            // "Back to level select" reloads the scene, which needs it in the build list.
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = level2;
            Debug.Log("[Lighthouse] Level 2 ready. Press Play → pick 'Night Watch'. Aim the beam at ships and the rocks ahead of them.");
            return director;
        }

        static void SetArray(SerializedProperty prop, params GameObject[] items)
        {
            prop.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }
    }
}
