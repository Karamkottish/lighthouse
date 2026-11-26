using System.IO;
using Lighthouse.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using static Lighthouse.EditorTools.SetupUtil;

namespace Lighthouse.EditorTools
{
    /// <summary>
    /// One-click setup for docs/03-level-1-harbor-clearance.md: inspection buoys, the ClearanceDirector,
    /// the UI Toolkit panel (PanelSettings + UIDocument), and switches off M2's test spawner.
    /// Menu: Lighthouse → Level 1 · Harbor Clearance. Safe to re-run.
    /// </summary>
    public static class Level1SetupMenu
    {
        const string ScenePath = "Assets/Scenes/Bay.unity";
        const string ShipPrefabPath = "Assets/Prefabs/Ship.prefab";
        const string UxmlPath = "Assets/UI/Clearance.uxml";
        const string ThemePath = "Assets/UI/LighthouseTheme.tss";
        const string PanelSettingsPath = "Assets/UI/LighthousePanelSettings.asset";

        // WEST → EAST. The middle three are always on; the outer two are unlocked by the "Extra inspection buoy" upgrade.
        // Spacing and the south lane were verified with hull-vs-hull traffic simulation (docs/04, section 4).
        static readonly Vector3[] AnchoragePositions =
        {
            new Vector3(-26f, 0f, 26f),
            new Vector3(-12f, 0f, 17f),
            new Vector3(2f, 0f, 24f),
            new Vector3(16f, 0f, 17f),
            new Vector3(30f, 0f, 26f),
        };

        [MenuItem("Lighthouse/Level 1 · Harbor Clearance (inspect ships, earn money)", priority = 80)]
        static void BuildMenu() => Build(askToSave: true);

        /// <summary>Also called by the Upgrade Shop menu, which then adds the shop on top.</summary>
        internal static ClearanceDirector Build(bool askToSave)
        {
            if (askToSave && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return null;
            if (!File.Exists(ScenePath) || !File.Exists(ShipPrefabPath))
            {
                EditorUtility.DisplayDialog("Lighthouse", "Run the M1 and M2 menus first (Bay scene and Ship prefab are needed).", "OK");
                return null;
            }
            var uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath);
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
            if (uxml == null || theme == null)
            {
                EditorUtility.DisplayDialog("Lighthouse", "Assets/UI/Clearance.uxml or LighthouseTheme.tss is missing. Run the copy script again.", "OK");
                return null;
            }

            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "Level 1 - Harbor Clearance" || root.name == "Inspection Buoys" || root.name == "Clearance UI")
                    Object.DestroyImmediate(root);
                else if (root.name == "ShipSpawner")
                    root.SetActive(false);                           // M2's test spawner is replaced by the director
            }

            // ---- Inspection buoys (where ships wait) -------------------------------------------
            Material buoyBody = LitMaterial("M_BuoyYellow", "#E8B923", 0.5f);
            Material buoyLamp = LitMaterial("M_BuoyLamp", "#3A3010", 0.5f, emissionHex: "#FFD54A", emissionMultiplier: 2.5f);
            var buoysRoot = new GameObject("Inspection Buoys").transform;
            var anchorages = new Transform[AnchoragePositions.Length];
            for (int i = 0; i < AnchoragePositions.Length; i++)
            {
                var anchor = new GameObject($"Anchorage {(char)('A' + i)}").transform;
                anchor.SetParent(buoysRoot, false);
                anchor.position = AnchoragePositions[i];
                anchorages[i] = anchor;

                // The buoy floats 2.4 units to the side, so the waiting ship doesn't sit on top of it.
                var buoy = new GameObject("Buoy").transform;
                buoy.SetParent(anchor, false);
                buoy.localPosition = new Vector3(2.4f, 0f, 0f);
                Prim(buoy, "Body", PrimitiveType.Cylinder, new Vector3(0f, 0.25f, 0f), new Vector3(0.45f, 0.35f, 0.45f), buoyBody, keepCollider: false);
                Prim(buoy, "Cage", PrimitiveType.Cylinder, new Vector3(0f, 0.85f, 0f), new Vector3(0.08f, 0.3f, 0.08f), buoyBody, keepCollider: false);
                Prim(buoy, "Lamp", PrimitiveType.Sphere, new Vector3(0f, 1.2f, 0f), new Vector3(0.18f, 0.18f, 0.18f), buoyLamp, keepCollider: false);
                foreach (Renderer r in buoy.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                buoy.gameObject.AddComponent<FloatOnOcean>();
            }

            // ---- Director ------------------------------------------------------------------------
            var shipPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ShipPrefabPath).GetComponent<ShipController>();
            HarborMouth harbor = null;
            foreach (GameObject root in scene.GetRootGameObjects())
                if (harbor == null) harbor = root.GetComponentInChildren<HarborMouth>(true);

            var directorGo = new GameObject("Level 1 - Harbor Clearance");
            var director = directorGo.AddComponent<ClearanceDirector>();
            var so = new SerializedObject(director);
            so.FindProperty("shipPrefab").objectReferenceValue = shipPrefab;
            so.FindProperty("harbor").objectReferenceValue = harbor;
            SerializedProperty anchors = so.FindProperty("anchorages");
            anchors.arraySize = anchorages.Length;
            for (int i = 0; i < anchorages.Length; i++) anchors.GetArrayElementAtIndex(i).objectReferenceValue = anchorages[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            // ---- UI Toolkit: PanelSettings asset + UIDocument --------------------------------------
            var panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (panelSettings == null)
            {
                panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panelSettings, PanelSettingsPath);
            }
            panelSettings.themeStyleSheet = theme;
            panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;   // like CSS rem scaling: 1920×1080 design size
            panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panelSettings.match = 0.5f;
            EditorUtility.SetDirty(panelSettings);

            var uiGo = new GameObject("Clearance UI");
            var doc = uiGo.AddComponent<UIDocument>();
            doc.panelSettings = panelSettings;
            doc.visualTreeAsset = uxml;
            var ui = uiGo.AddComponent<ClearanceUI>();
            var uiSo = new SerializedObject(ui);
            uiSo.FindProperty("director").objectReferenceValue = director;
            uiSo.FindProperty("viewCamera").objectReferenceValue = Camera.main;
            uiSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = directorGo;
            Debug.Log("[Lighthouse] Level 1 ready. Press Play: ships stop at the yellow buoys; click one to inspect. " +
                      "Y = approve, N = deny. Reset money/shift: right-click the ClearanceDirector component → Reset Level 1 progress.");
            return director;
        }
    }
}
