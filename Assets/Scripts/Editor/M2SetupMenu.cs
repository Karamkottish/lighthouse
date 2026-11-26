using Lighthouse.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using static Lighthouse.EditorTools.SetupUtil;

namespace Lighthouse.EditorTools
{
    /// <summary>
    /// One-click version of docs/02-milestone-2-ships.md, sections 4–5: ship materials, the Ship prefab,
    /// the harbor (piers, red/green lights, route, trigger) and the spawner.
    /// Menu: Lighthouse → M2 · Build ships + harbor. Safe to re-run (rebuilds Harbor, ShipSpawner and the prefab).
    /// </summary>
    public static class M2SetupMenu
    {
        const string ScenePath = "Assets/Scenes/Bay.unity";
        const string PrefabDir = "Assets/Prefabs";
        const string ShipPrefabPath = "Assets/Prefabs/Ship.prefab";

        [MenuItem("Lighthouse/M2 · Build ships + harbor", priority = 40)]
        static void BuildShipsAndHarborMenu() => BuildShipsAndHarbor(askToSave: true);

        /// <summary>Also called by the Ocean + Daylight menu to rebuild the ship prefab.</summary>
        internal static void BuildShipsAndHarbor(bool askToSave)
        {
            if (askToSave && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath)
            {
                if (!System.IO.File.Exists(ScenePath))
                {
                    EditorUtility.DisplayDialog("Lighthouse", "Run 'Lighthouse → M1 · Do everything' first (the Bay scene is missing).", "OK");
                    return;
                }
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            // ---- Section 4: materials (palette: docs/visual-style-guide.md) ---------------------
            Material hull = LitMaterial("M_Hull", "#3A2A20", 0.3f);
            Material sail = LitMaterial("M_Sail", "#D8CFC0", 0.15f);
            Material lantern = LitMaterial("M_ShipLantern", "#3A2A10", 0.6f, emissionHex: "#FFB347", emissionMultiplier: 3f);
            Material stone = LitMaterial("M_Pier", "#2E3440", 0.3f);
            Material red = LitMaterial("M_HarborRed", "#3A1010", 0.5f, emissionHex: "#FF4D4D", emissionMultiplier: 3f);
            Material green = LitMaterial("M_HarborGreen", "#0F3A24", 0.5f, emissionHex: "#3DFF9A", emissionMultiplier: 3f);
            Material wake = ParticleMaterial("M_Wake", additive: false);

            // ---- 5.1 Ship prefab ------------------------------------------------------------------
            ShipController shipPrefab = BuildShipPrefab(hull, sail, lantern, wake);

            // ---- 5.2 Harbor + 5.3 spawner (rebuild if they exist) -------------------------------
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == "Harbor" || root.name == "ShipSpawner")
                    Object.DestroyImmediate(root);

            HarborMouth harbor = BuildHarbor(stone, red, green);

            var spawnerGo = new GameObject("ShipSpawner");             // at the origin = the lighthouse
            var spawner = spawnerGo.AddComponent<ShipSpawner>();
            var so = new SerializedObject(spawner);
            so.FindProperty("shipPrefab").objectReferenceValue = shipPrefab;
            so.FindProperty("harbor").objectReferenceValue = harbor;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = harbor.gameObject;
            Debug.Log("[Lighthouse] M2 built: Ship prefab, Harbor, ShipSpawner. Press Play: a ship appears after 2 s, N launches more.");
        }

        static ShipController BuildShipPrefab(Material hull, Material sail, Material lantern, Material wake)
        {
            EnsureFolder("Assets", "Prefabs");

            var root = new GameObject("Ship");

            // Physics: flat body that slides on the water (Rigidbody constraints keep it level).
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 1f;
            rb.linearDamping = 0.5f;                                  // water drag → top speed = 1.5 / 0.5 = 3 u/s
            rb.angularDamping = 0.5f;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            rb.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.35f, 0.1f);
            box.size = new Vector3(1.1f, 0.8f, 2.9f);

            // Visual child: everything that bobs. Its primitives have no colliders (the root box is enough).
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            Prim(visual, "Hull", PrimitiveType.Cube, new Vector3(0f, 0.25f, 0f), new Vector3(1.0f, 0.5f, 2.2f), hull, keepCollider: false);
            Prim(visual, "Bow", PrimitiveType.Cube, new Vector3(0f, 0.25f, 1.1f), new Vector3(0.707f, 0.5f, 0.707f), hull, new Vector3(0f, 45f, 0f), keepCollider: false);
            Prim(visual, "Cabin", PrimitiveType.Cube, new Vector3(0f, 0.65f, -0.55f), new Vector3(0.7f, 0.35f, 0.8f), sail, keepCollider: false);
            Prim(visual, "Mast", PrimitiveType.Cylinder, new Vector3(0f, 1.4f, 0.35f), new Vector3(0.08f, 0.9f, 0.08f), hull, keepCollider: false);
            Prim(visual, "Sail", PrimitiveType.Cube, new Vector3(0f, 1.45f, 0.05f), new Vector3(0.04f, 1.1f, 0.6f), sail, keepCollider: false);
            Prim(visual, "Lantern", PrimitiveType.Sphere, new Vector3(0f, 2.38f, 0.35f), new Vector3(0.2f, 0.2f, 0.2f), lantern, keepCollider: false);
            foreach (Renderer r in visual.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            visual.gameObject.AddComponent<ShipBob>();

            // Wake: a trail lying flat on the water. TransformZ alignment = the ribbon faces this object's +Z,
            // and the −90° X rotation points +Z straight up. It lives under Visual, so it rides the waves
            // with the hull (Visual sits at water height − draft; +0.2 puts the wake just above the surface).
            var wakeGo = new GameObject("Wake");
            wakeGo.transform.SetParent(visual, false);
            wakeGo.transform.localPosition = new Vector3(0f, 0.2f, -1.2f);
            wakeGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var trail = wakeGo.AddComponent<TrailRenderer>();
            trail.time = 2.5f;
            trail.minVertexDistance = 0.15f;
            trail.alignment = LineAlignment.TransformZ;
            trail.widthMultiplier = 1f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.6f)); // a wake spreads as it ages
            var gradient = new Gradient();
            Color foam = Hex("#CFE8F0");
            gradient.SetKeys(
                new[] { new GradientColorKey(foam, 0f), new GradientColorKey(foam, 1f) },
                new[] { new GradientAlphaKey(0.35f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;
            trail.sharedMaterial = wake;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;

            var ship = root.AddComponent<ShipController>();
            var so = new SerializedObject(ship);
            so.FindProperty("visual").objectReferenceValue = visual;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Save as a prefab asset (like exporting a reusable component), then remove the scene copy.
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, ShipPrefabPath);
            Object.DestroyImmediate(root);
            return prefab.GetComponent<ShipController>();
        }

        static HarborMouth BuildHarbor(Material stone, Material red, Material green)
        {
            // Harbor root sits in the middle of the entrance channel, south-west of the island.
            var harborGo = new GameObject("Harbor");
            Transform h = harborGo.transform;
            h.position = new Vector3(-12f, 0f, -14f);

            var trigger = harborGo.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 0.5f, 0f);
            trigger.size = new Vector3(5f, 2f, 3f);

            Prim(h, "PierWest", PrimitiveType.Cube, new Vector3(-3.5f, 0.4f, -1f), new Vector3(1f, 0.8f, 8f), stone);
            Prim(h, "PierEast", PrimitiveType.Cube, new Vector3(3.5f, 0.4f, -1f), new Vector3(1f, 0.8f, 8f), stone);
            Prim(h, "Quay", PrimitiveType.Cube, new Vector3(0f, 0.4f, -5.5f), new Vector3(8f, 0.8f, 1f), stone);
            Prim(h, "PostWest", PrimitiveType.Cylinder, new Vector3(-3.5f, 1.2f, 3f), new Vector3(0.25f, 0.4f, 0.25f), stone, keepCollider: false);
            Prim(h, "PostEast", PrimitiveType.Cylinder, new Vector3(3.5f, 1.2f, 3f), new Vector3(0.25f, 0.4f, 0.25f), stone, keepCollider: false);

            // IALA region A: entering harbor (heading south here), RED is on PORT = east, GREEN on starboard = west.
            BuildHarborLight(h, "LampEast (port, red, steady)", new Vector3(3.5f, 1.75f, 3f), red, "#FF4D4D", HarborLight.Pattern.Steady);
            BuildHarborLight(h, "LampWest (starboard, green, blinking)", new Vector3(-3.5f, 1.75f, 3f), green, "#3DFF9A", HarborLight.Pattern.Blink);

            // Route: Offing (clear west of the island) → Approach (outside the mouth) → Berth (inside the basin).
            Transform offing = Waypoint(h, "Route 1 Offing", new Vector3(-1f, 0f, 22f));   // world (−13, 0, 8)
            Transform approach = Waypoint(h, "Route 2 Approach", new Vector3(0f, 0f, 8f)); // world (−12, 0, −6)
            Transform berth = Waypoint(h, "Route 3 Berth", new Vector3(0f, 0f, -3f));      // world (−12, 0, −17)

            var mouth = harborGo.AddComponent<HarborMouth>();
            var so = new SerializedObject(mouth);
            SerializedProperty route = so.FindProperty("route");
            route.arraySize = 3;
            route.GetArrayElementAtIndex(0).objectReferenceValue = offing;
            route.GetArrayElementAtIndex(1).objectReferenceValue = approach;
            route.GetArrayElementAtIndex(2).objectReferenceValue = berth;
            so.ApplyModifiedPropertiesWithoutUndo();
            return mouth;
        }

        static void BuildHarborLight(Transform parent, string name, Vector3 localPos, Material mat, string hex, HarborLight.Pattern pattern)
        {
            GameObject lamp = Prim(parent, name, PrimitiveType.Sphere, localPos, new Vector3(0.3f, 0.3f, 0.3f), mat, keepCollider: false);

            var lightGo = new GameObject("PointLight");
            lightGo.transform.SetParent(lamp.transform, false);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = Hex(hex);
            light.range = 7f;
            light.intensity = 6f;
            light.shadows = LightShadows.None;
            light.lightmapBakeType = LightmapBakeType.Realtime;

            var harborLight = lamp.AddComponent<HarborLight>();
            var so = new SerializedObject(harborLight);
            so.FindProperty("pattern").enumValueIndex = (int)pattern;
            so.FindProperty("pointLight").objectReferenceValue = light;
            so.FindProperty("lampRenderer").objectReferenceValue = lamp.GetComponent<Renderer>();
            so.FindProperty("color").colorValue = Hex(hex);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Transform Waypoint(Transform parent, string name, Vector3 localPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }
    }
}
