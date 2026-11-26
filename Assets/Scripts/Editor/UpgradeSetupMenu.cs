using System.Collections.Generic;
using Lighthouse.Core;
using Lighthouse.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using static Lighthouse.EditorTools.SetupUtil;

namespace Lighthouse.EditorTools
{
    /// <summary>
    /// One-click setup for docs/04-upgrade-shop-and-realistic-ships.md:
    /// rebuilds Level 1 (5 buoys), creates a material for every ship paint, builds the harbor's upgrade
    /// buildings (cranes, lounge, records antenna, coast guard cutter) as saved mesh assets, adds the shop UI,
    /// and wires everything to the ClearanceDirector. Menu: Lighthouse → L1½ · Upgrade Shop + realistic ships.
    /// </summary>
    public static class UpgradeSetupMenu
    {
        const string GeneratedDir = "Assets/Generated";
        const string PcUrpAsset = "Assets/Settings/PC_RPAsset.asset";

        // Palette for every ShipPaint slot: hex, smoothness, metallic, emission (null = none).
        static readonly Dictionary<ShipPaint, (string hex, float smooth, float metal, string emission)> Palette =
            new Dictionary<ShipPaint, (string, float, float, string)>
        {
            { ShipPaint.HullNavy, ("#22324A", 0.4f, 0f, null) },
            { ShipPaint.HullRed, ("#7A2B26", 0.4f, 0f, null) },
            { ShipPaint.HullGreen, ("#2F4F3A", 0.4f, 0f, null) },
            { ShipPaint.HullBlack, ("#1C1F24", 0.4f, 0f, null) },
            { ShipPaint.HullWhite, ("#EEF0F0", 0.45f, 0f, null) },
            { ShipPaint.HullBlue, ("#2A5C8C", 0.4f, 0f, null) },
            { ShipPaint.Antifouling, ("#8E2F24", 0.2f, 0f, null) },
            { ShipPaint.BootTop, ("#15171A", 0.35f, 0f, null) },
            { ShipPaint.BootTopBlue, ("#1F3F73", 0.35f, 0f, null) },
            { ShipPaint.Superstructure, ("#F1F2EE", 0.3f, 0f, null) },
            { ShipPaint.Glass, ("#1A2430", 0.92f, 0.2f, null) },
            { ShipPaint.DeckGreen, ("#5B6E57", 0.2f, 0f, null) },
            { ShipPaint.DeckGrey, ("#7A7F80", 0.2f, 0f, null) },
            { ShipPaint.DeckTeak, ("#A8794A", 0.25f, 0f, null) },
            { ShipPaint.FunnelBlack, ("#1A1C20", 0.35f, 0f, null) },
            { ShipPaint.FunnelRed, ("#B23A2E", 0.35f, 0f, null) },
            { ShipPaint.FunnelBlue, ("#2C5DA0", 0.35f, 0f, null) },
            { ShipPaint.FunnelYellow, ("#E0B23A", 0.35f, 0f, null) },
            { ShipPaint.Lifeboat, ("#F26B1D", 0.4f, 0f, null) },
            { ShipPaint.Metal, ("#9AA3A8", 0.55f, 0.6f, null) },
            { ShipPaint.Sail, ("#F7F6F0", 0.1f, 0f, null) },
            { ShipPaint.Container0, ("#C8553D", 0.25f, 0f, null) },
            { ShipPaint.Container1, ("#2E86AB", 0.25f, 0f, null) },
            { ShipPaint.Container2, ("#F2A541", 0.25f, 0f, null) },
            { ShipPaint.Container3, ("#3C8D5A", 0.25f, 0f, null) },
            { ShipPaint.Container4, ("#8E5572", 0.25f, 0f, null) },
            { ShipPaint.Container5, ("#D9D4C7", 0.25f, 0f, null) },
            { ShipPaint.NavRed, ("#3A0E0C", 0.6f, 0f, "#FF3B30") },
            { ShipPaint.NavGreen, ("#0C3A1E", 0.6f, 0f, "#2BFF88") },
            { ShipPaint.NavWhite, ("#3A3830", 0.6f, 0f, "#FFF4E0") },
            { ShipPaint.CoastGuardRed, ("#C8202F", 0.4f, 0f, null) },
            { ShipPaint.CraneRed, ("#C0392B", 0.35f, 0.1f, null) },
            { ShipPaint.Concrete, ("#8A8F94", 0.15f, 0f, null) },
            { ShipPaint.RoofGrey, ("#55595E", 0.3f, 0f, null) },
            // Wet, dark rock; emission on (black) so a captain "noticing" it can make it glint via a property block.
            { ShipPaint.Rock, ("#3A3F47", 0.4f, 0f, "#000000") },
        };

        [MenuItem("Lighthouse/L1½ · Upgrade Shop + realistic ships", priority = 90)]
        static void BuildMenu() => Build(askToSave: true);

        /// <summary>Also called by the Level 2 menu. Returns the Level 1 director (which holds the ship material set).</summary>
        internal static ClearanceDirector Build(bool askToSave)
        {
            if (askToSave && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return null;
            ClearanceDirector director = Level1SetupMenu.Build(askToSave: false);   // 5 buoys, director, clearance UI
            if (director == null) return null;
            Scene scene = SceneManager.GetActiveScene();

            // ---- 1. A material for every ship paint ------------------------------------------------
            var set = director.gameObject.AddComponent<ShipMaterialSet>();
            var setSo = new SerializedObject(set);
            SerializedProperty mats = setSo.FindProperty("materials");
            mats.arraySize = ShipMaterialSet.SlotCount;
            foreach (KeyValuePair<ShipPaint, (string hex, float smooth, float metal, string emission)> p in Palette)
            {
                Material m = LitMaterial("M_Ship_" + p.Key, p.Value.hex, p.Value.smooth, p.Value.emission, 4f, p.Value.metal);
                mats.GetArrayElementAtIndex((int)p.Key).objectReferenceValue = m;
            }
            setSo.ApplyModifiedPropertiesWithoutUndo();

            // ---- 2. Harbor upgrade buildings (start hidden; BaseUpgradeVisuals shows them) ---------------
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == "Base Upgrades") Object.DestroyImmediate(root);
            if (!AssetDatabase.IsValidFolder(GeneratedDir)) AssetDatabase.CreateFolder("Assets", "Generated");

            var baseRoot = new GameObject("Base Upgrades").transform;
            // A small concrete quay next to the east pier: always there, it's where the base grows.
            Prim(baseRoot, "Quay Platform", PrimitiveType.Cube, new Vector3(-6f, 0.4f, -15f), new Vector3(4f, 0.8f, 4f), set.Get(ShipPaint.Concrete));

            MeshData craneMesh = ShipBlueprints.HarborCrane();
            var cranes = new[]
            {
                Static(baseRoot, "Crane 1", craneMesh, set, "Crane", new Vector3(-8.5f, 0.8f, -13.2f), 90f),
                Static(baseRoot, "Crane 2", craneMesh, set, "Crane", new Vector3(-8.5f, 0.8f, -16.2f), 90f),
                Static(baseRoot, "Crane 3", craneMesh, set, "Crane", new Vector3(-15.5f, 0.8f, -14.7f), -90f),
            };
            var lounge = new[]
            {
                Static(baseRoot, "Lounge (level 1)", ShipBlueprints.Lounge(1), set, "Lounge1", new Vector3(-6f, 0.8f, -15.2f), 0f),
                Static(baseRoot, "Lounge (level 2)", ShipBlueprints.Lounge(2), set, "Lounge2", new Vector3(-6f, 0.8f, -15.2f), 0f),
            };

            var antennaMesh = new MeshData();
            antennaMesh.Box(new System.Numerics.Vector3(0f, 0.15f, 0f), new System.Numerics.Vector3(0.3f, 0.3f, 0.22f), ShipPaint.Superstructure);
            antennaMesh.Cylinder(new System.Numerics.Vector3(0f, 0.3f, 0f), new System.Numerics.Vector3(0f, 1.1f, 0f), 0.02f, 6, ShipPaint.Metal);
            antennaMesh.Ellipsoid(new System.Numerics.Vector3(0.08f, 0.95f, 0f), new System.Numerics.Vector3(0.03f, 0.14f, 0.14f), ShipPaint.Superstructure, 4, 10);
            antennaMesh.Ellipsoid(new System.Numerics.Vector3(0f, 1.13f, 0f), new System.Numerics.Vector3(0.025f, 0.025f, 0.025f), ShipPaint.NavRed, 3, 6);
            GameObject antenna = Static(baseRoot, "Records Antenna", antennaMesh, set, "RecordsAntenna", new Vector3(-4.6f, 0.8f, -16.3f), 0f);

            ShipModelData cutterModel = ShipBlueprints.CoastGuardCutter();
            GameObject cutter = Static(baseRoot, "Coast Guard Cutter", cutterModel.Body, set, "CoastGuardCutter", new Vector3(-2.6f, 0f, -15f), 0f);
            if (cutterModel.Radar != null)
            {
                GameObject radar = Static(cutter.transform, "Radar", cutterModel.Radar, set, "CoastGuardRadar",
                    new Vector3(cutterModel.RadarPivot.X, cutterModel.RadarPivot.Y, cutterModel.RadarPivot.Z), 0f, worldSpace: false);
                radar.AddComponent<Spinner>();
            }
            cutter.AddComponent<FloatOnOcean>();

            foreach (GameObject go in cranes) go.SetActive(false);
            foreach (GameObject go in lounge) go.SetActive(false);
            antenna.SetActive(false);
            cutter.SetActive(false);

            Renderer lanternGlass = null;
            LighthouseBeam beam = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (beam == null) beam = root.GetComponentInChildren<LighthouseBeam>(true);
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                    if (r.name == "LanternGlass") lanternGlass = r;
            }

            var visuals = baseRoot.gameObject.AddComponent<BaseUpgradeVisuals>();
            var vSo = new SerializedObject(visuals);
            SetArray(vSo.FindProperty("cranes"), cranes);
            SetArray(vSo.FindProperty("loungeStages"), lounge);
            vSo.FindProperty("recordsAntenna").objectReferenceValue = antenna;
            vSo.FindProperty("coastGuardCutter").objectReferenceValue = cutter;
            vSo.FindProperty("lanternGlass").objectReferenceValue = lanternGlass;
            vSo.ApplyModifiedPropertiesWithoutUndo();

            // ---- 3. Wire the director ----------------------------------------------------------------
            var dSo = new SerializedObject(director);
            dSo.FindProperty("shipMaterials").objectReferenceValue = set;
            dSo.FindProperty("beam").objectReferenceValue = beam;
            dSo.FindProperty("baseVisuals").objectReferenceValue = visuals;
            dSo.ApplyModifiedPropertiesWithoutUndo();

            // ---- 4. Shop UI on the same UIDocument as the clearance UI ---------------------------------
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name != "Clearance UI") continue;
                var shop = root.AddComponent<UpgradeShopUI>();
                var sSo = new SerializedObject(shop);
                sSo.FindProperty("backendBehaviour").objectReferenceValue = director;
                sSo.FindProperty("shopTemplate").objectReferenceValue = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>("Assets/UI/UpgradeShop.uxml");
                sSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // ---- 5. Desktop quality: 4× MSAA on the PC render asset (used by Windows builds) -----------
            var pc = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PcUrpAsset);
            if (pc != null)
            {
                var pcSo = new SerializedObject(pc);
                SerializedProperty msaa = pcSo.FindProperty("m_MSAA");
                if (msaa != null) msaa.intValue = 4;
                pcSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(pc);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = director.gameObject;
            Debug.Log("[Lighthouse] Upgrade Shop ready. Press Play → UPGRADE SHOP (top bar). For testing: right-click the " +
                      "Clearance Director component → 'Cheat: add $1000'.");
            return director;
        }

        /// <summary>
        /// A model whose mesh is SAVED as an asset (Assets/Generated), so the scene keeps it after reloading.
        /// (Runtime ships use temporary meshes instead; those are freed by OwnedMesh.)
        /// </summary>
        static GameObject Static(Transform parent, string name, MeshData data, ShipMaterialSet set, string assetName,
                                 Vector3 position, float yaw, bool worldSpace = true)
        {
            string path = $"{GeneratedDir}/{assetName}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            Material[] materials;
            if (mesh == null)
            {
                mesh = ShipModelBuilder.ToMesh(data, set, out materials, assetName);
                AssetDatabase.CreateAsset(mesh, path);
            }
            else
            {
                // Rebuild into the existing asset so references stay valid.
                Mesh fresh = ShipModelBuilder.ToMesh(data, set, out materials, assetName);
                EditorUtility.CopySerialized(fresh, mesh);
                Object.DestroyImmediate(fresh);
            }

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (worldSpace) go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            else { go.transform.localPosition = position; go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f); }
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            return go;
        }

        static void SetArray(SerializedProperty prop, GameObject[] items)
        {
            prop.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }
    }
}
