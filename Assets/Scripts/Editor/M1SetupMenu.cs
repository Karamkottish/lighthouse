using System.IO;
using Lighthouse.Game;
using Unity.CodeEditor;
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
    /// One-click version of docs/01-milestone-1-the-bay.md, sections 2 (render settings), 4 (materials) and 5 (scene).
    /// Menu: Lighthouse → M1 · …   Safe to run again: it rebuilds the Sea / Lighthouse / Rain objects
    /// and overwrites the M1 materials and volume profile with the style-guide values.
    ///
    /// Read the M1 doc alongside it: every value here is explained there. The code is also a good
    /// tour of the Unity editor API (AssetDatabase, SerializedObject, materials, particles, volumes).
    /// Editor-only assembly (Lighthouse.Editor), so none of this ships in the web build.
    /// </summary>
    public static class M1SetupMenu
    {
        const string MobileUrpAsset = "Assets/Settings/Mobile_RPAsset.asset";
        const string ScenePathOld = "Assets/Scenes/SampleScene.unity";
        const string ScenePath = "Assets/Scenes/Bay.unity";
        const string VolumeProfilePath = "Assets/Settings/BayVolumeProfile.asset";
        const string VsCodePath = @"%LOCALAPPDATA%\Programs\Microsoft VS Code\Code.exe";

        // ------------------------------------------------------------------ menu items

        [MenuItem("Lighthouse/M1 · Do everything (settings + materials + scene)", priority = 0)]
        static void DoEverything()
        {
            ConfigureProject();
            BuildScene();
        }

        [MenuItem("Lighthouse/M1 · 1. Configure project settings", priority = 20)]
        static void ConfigureProject()
        {
            // Section 2: the URP asset the Web platform uses (Quality level "Mobile").
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(MobileUrpAsset);
            if (urp != null)
            {
                // SerializedObject edits the asset exactly like the Inspector would (with undo + dirty flag).
                var so = new SerializedObject(urp);
                SetInt(so, "m_MSAA", 2);                        // 2x MSAA
                SetFloat(so, "m_RenderScale", 1f);              // full resolution on desktop
                SetBool(so, "m_SupportsHDR", true);             // emissive > 1 can bloom
                SetBool(so, "m_MainLightShadowsSupported", false);
                SetInt(so, "m_AdditionalLightsRenderingMode", 1); // per pixel
                SetInt(so, "m_AdditionalLightsPerObjectLimit", 4);
                SetBool(so, "m_AdditionalLightShadowsSupported", false);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(urp);
                Debug.Log("[Lighthouse] Mobile_RPAsset: MSAA 2x, Render Scale 1, HDR on, no shadows, 4 per-pixel lights.");
            }
            else
            {
                Debug.LogWarning($"[Lighthouse] {MobileUrpAsset} not found: set the URP asset by hand (M1 doc, section 2).");
            }

            // VS Code as the script editor + regenerate the .csproj files for IntelliSense.
            string code = System.Environment.ExpandEnvironmentVariables(VsCodePath);
            if (File.Exists(code))
            {
                CodeEditor.SetExternalScriptEditor(code);
                CodeEditor.CurrentEditor.SyncAll();
                Debug.Log("[Lighthouse] External script editor = VS Code, project files regenerated.");
            }

            AssetDatabase.SaveAssets();
        }

        [MenuItem("Lighthouse/M1 · 2. Build materials + The Bay scene", priority = 21)]
        static void BuildScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Scene scene = OpenBayScene();

            // ---- Section 4: materials (palette from docs/visual-style-guide.md) -------------
            Material sea = LitMaterial("M_Sea", "#0A1E2C", 0.85f);
            Material rock = LitMaterial("M_Rock", "#1F232B", 0.35f);
            Material white = LitMaterial("M_TowerWhite", "#E9E4D8", 0.2f);
            Material red = LitMaterial("M_TowerRed", "#B3262E", 0.25f);
            Material roof = LitMaterial("M_Roof", "#5E1A1F", 0.3f);
            Material glass = LitMaterial("M_LanternGlass", "#2A2418", 0.6f, emissionHex: "#FFC861", emissionMultiplier: 4f);
            Material beam = BeamConeMaterial("M_BeamCone");
            Material rain = RainMaterial("M_Rain");

            // Remove what a previous run built, so the menu can be re-run safely.
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == "Sea" || root.name == "Lighthouse" || root.name == "Rain")
                    Object.DestroyImmediate(root);

            // ---- 5.1 Environment light, fog, moon, camera -------------------------------
            Light moon = SetupMoon(scene);
            RenderSettings.skybox = null;
            RenderSettings.sun = moon;
            RenderSettings.ambientMode = AmbientMode.Flat;            // "Source: Color"
            RenderSettings.ambientLight = Hex("#0F1A2E");
            RenderSettings.fog = true;
            RenderSettings.fogColor = Hex("#0B1526");
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.018f;                       // M1 formula 6

            Camera cam = SetupCamera(scene);

            // ---- 5.2 Sea (skipped once the wave ocean from "Ocean + Daylight" exists) --------
            bool hasOcean = false;
            foreach (GameObject root in scene.GetRootGameObjects()) hasOcean |= root.name == "Ocean";
            if (!hasOcean)
            {
                GameObject seaGo = GameObject.CreatePrimitive(PrimitiveType.Plane);
                seaGo.name = "Sea";
                seaGo.transform.localScale = new Vector3(30f, 1f, 30f);
                seaGo.GetComponent<MeshRenderer>().sharedMaterial = sea;
                Object.DestroyImmediate(seaGo.GetComponent<Collider>());  // ships float with locked Y (M2)
            }

            // ---- 5.3 Island + lighthouse ----------------------------------------------------
            var lighthouse = new GameObject("Lighthouse").transform;
            Prim(lighthouse, "Island", PrimitiveType.Cylinder, new Vector3(0f, 0.3f, 0f), new Vector3(9f, 0.3f, 9f), rock);
            Prim(lighthouse, "BoulderA", PrimitiveType.Sphere, new Vector3(3.2f, 0.5f, 2.4f), new Vector3(2.2f, 1.4f, 1.8f), rock);
            Prim(lighthouse, "BoulderB", PrimitiveType.Sphere, new Vector3(-3.5f, 0.4f, -1.8f), new Vector3(1.6f, 1.0f, 2.0f), rock);
            Prim(lighthouse, "Tower", PrimitiveType.Cylinder, new Vector3(0f, 4.6f, 0f), new Vector3(1.6f, 4f, 1.6f), white);
            Prim(lighthouse, "StripeLow", PrimitiveType.Cylinder, new Vector3(0f, 2.6f, 0f), new Vector3(1.64f, 0.5f, 1.64f), red);
            Prim(lighthouse, "StripeHigh", PrimitiveType.Cylinder, new Vector3(0f, 6.2f, 0f), new Vector3(1.64f, 0.5f, 1.64f), red);
            Prim(lighthouse, "Gallery", PrimitiveType.Cylinder, new Vector3(0f, 8.7f, 0f), new Vector3(2.4f, 0.1f, 2.4f), roof);
            Prim(lighthouse, "LanternGlass", PrimitiveType.Cylinder, new Vector3(0f, 9.4f, 0f), new Vector3(1.3f, 0.6f, 1.3f), glass);
            Prim(lighthouse, "Roof", PrimitiveType.Sphere, new Vector3(0f, 10.15f, 0f), new Vector3(1.5f, 0.9f, 1.5f), roof);

            // ---- 5.4 Lamp head, spot light, beam cone, LighthouseBeam -------------------------
            var lampHead = new GameObject("LampHead").transform;
            lampHead.SetParent(lighthouse, false);
            lampHead.localPosition = new Vector3(0f, 9.4f, 0f);

            var lightGo = new GameObject("BeamLight");
            lightGo.transform.SetParent(lampHead, false);
            lightGo.transform.localPosition = new Vector3(0f, 0f, 0.7f);
            Light spot = lightGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.color = Hex("#FFE3A3");
            spot.shadows = LightShadows.None;
            spot.lightmapBakeType = LightmapBakeType.Realtime;
            spot.spotAngle = 40f;      // the script overwrites these every frame in Play mode
            spot.range = 35f;
            spot.intensity = 445f;

            var coneGo = new GameObject("BeamCone");
            coneGo.transform.SetParent(lampHead, false);
            coneGo.transform.localPosition = new Vector3(0f, 0f, 0.7f);
            coneGo.AddComponent<MeshFilter>();
            coneGo.AddComponent<MeshRenderer>().sharedMaterial = beam;
            coneGo.AddComponent<BeamConeMesh>();

            var beamScript = lampHead.gameObject.AddComponent<LighthouseBeam>();
            var beamSo = new SerializedObject(beamScript);          // private [SerializeField]s, like dragging in the Inspector
            beamSo.FindProperty("viewCamera").objectReferenceValue = cam;
            beamSo.FindProperty("beamLight").objectReferenceValue = spot;
            beamSo.FindProperty("beamCone").objectReferenceValue = coneGo.transform;
            beamSo.ApplyModifiedPropertiesWithoutUndo();

            // ---- 5.5 Rain -------------------------------------------------------------------
            BuildRain(rain);

            // ---- 5.6 Post-processing ---------------------------------------------------------
            SetupVolume(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = lampHead.gameObject;
            Debug.Log("[Lighthouse] The Bay is built. Press Play, click the Game view, move the mouse over the sea, scroll to focus.");
        }

        // ------------------------------------------------------------------ scene pieces

        static Scene OpenBayScene()
        {
            if (!File.Exists(ScenePath) && File.Exists(ScenePathOld))
            {
                string error = AssetDatabase.RenameAsset(ScenePathOld, "Bay");
                if (!string.IsNullOrEmpty(error)) Debug.LogWarning("[Lighthouse] Could not rename SampleScene: " + error);
            }
            if (File.Exists(ScenePath)) return EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            Scene created = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            EditorSceneManager.SaveScene(created, ScenePath);
            return created;
        }

        static Light SetupMoon(Scene scene)
        {
            Light moon = null;
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Light l in root.GetComponentsInChildren<Light>(true))
                    if (l.type == LightType.Directional) moon = l;

            if (moon == null) moon = new GameObject("Moon").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.name = "Moon";
            moon.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
            moon.color = Hex("#7F96D6");
            moon.intensity = 0.12f;
            moon.shadows = LightShadows.None;
            return moon;
        }

        static Camera SetupCamera(Scene scene)
        {
            Camera cam = null;
            foreach (GameObject root in scene.GetRootGameObjects())
                if (cam == null) cam = root.GetComponentInChildren<Camera>(true);
            if (cam == null)
            {
                cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
            }

            cam.transform.SetPositionAndRotation(new Vector3(0f, 20f, -30f), Quaternion.Euler(32f, 0f, 0f));
            cam.fieldOfView = 50f;
            cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Hex("#0B1526");                     // must equal the fog colour
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            if (cam.GetComponent<CameraSway>() == null) cam.gameObject.AddComponent<CameraSway>();
            return cam;
        }

        static void BuildRain(Material rainMaterial)
        {
            var go = new GameObject("Rain");
            go.transform.SetPositionAndRotation(new Vector3(0f, 22f, 12f), Quaternion.Euler(90f, 0f, 0f)); // emit downward
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // configure while stopped

            var main = ps.main;
            main.duration = 5f;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = 1.1f;
            main.startSpeed = 22f;
            main.startSize = 0.06f;
            Color c = Hex("#9FB6D6");
            c.a = 110f / 255f;
            main.startColor = c;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1500;

            var emission = ps.emission;
            emission.rateOverTime = 1000f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(70f, 60f, 1f);

            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-4f);          // all three axes must use the same curve mode
            velocity.y = new ParticleSystem.MinMaxCurve(0f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.02f;
            renderer.lengthScale = 3f;
            renderer.sharedMaterial = rainMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            ps.Play();
        }

        static void SetupVolume(Scene scene)
        {
            Volume volume = null;
            foreach (GameObject root in scene.GetRootGameObjects())
                if (volume == null) volume = root.GetComponentInChildren<Volume>(true);
            if (volume == null) volume = new GameObject("Global Volume").AddComponent<Volume>();
            volume.isGlobal = true;

            // Fresh profile asset each run, so it holds exactly the style-guide overrides.
            AssetDatabase.DeleteAsset(VolumeProfilePath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);

            var bloom = AddOverride<Bloom>(profile);
            bloom.threshold.Override(1f);
            bloom.intensity.Override(0.9f);
            bloom.scatter.Override(0.7f);
            bloom.highQualityFiltering.Override(false);

            AddOverride<Tonemapping>(profile).mode.Override(TonemappingMode.Neutral);

            var vignette = AddOverride<Vignette>(profile);
            vignette.intensity.Override(0.35f);
            vignette.smoothness.Override(0.5f);

            var color = AddOverride<ColorAdjustments>(profile);
            color.postExposure.Override(0.2f);
            color.contrast.Override(12f);
            color.saturation.Override(-5f);

            AddOverride<WhiteBalance>(profile).temperature.Override(-10f);

            var grain = AddOverride<FilmGrain>(profile);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.2f);

            EditorUtility.SetDirty(profile);
            volume.sharedProfile = profile;
        }

        static T AddOverride<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T component = profile.Add<T>(false);
            component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(component, profile); // overrides live as sub-assets of the profile
            return component;
        }

        // ------------------------------------------------------------------ materials
        // LitMaterial, MakeTransparent, LoadOrCreateMaterial, Prim and Hex live in SetupUtil (shared with M2+).

        /// <summary>URP/Unlit, Transparent, Additive, both faces: what the Inspector sets when you pick those options.</summary>
        static Material BeamConeMaterial(string name)
        {
            Material m = LoadOrCreateMaterial(name, "Universal Render Pipeline/Unlit");
            MakeTransparent(m, additive: true);
            m.SetFloat("_Cull", (float)CullMode.Off);                 // Render Face: Both
            m.SetColor("_BaseColor", Color.white);                   // BeamConeMesh sets the real tint at runtime
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material RainMaterial(string name) => ParticleMaterial(name, additive: false);

        // ------------------------------------------------------------------ helpers

        static void SetInt(SerializedObject so, string prop, int value)
        {
            SerializedProperty p = so.FindProperty(prop);
            if (p != null) p.intValue = value; else Debug.LogWarning($"[Lighthouse] URP property {prop} not found (Unity version difference?).");
        }

        static void SetFloat(SerializedObject so, string prop, float value)
        {
            SerializedProperty p = so.FindProperty(prop);
            if (p != null) p.floatValue = value; else Debug.LogWarning($"[Lighthouse] URP property {prop} not found.");
        }

        static void SetBool(SerializedObject so, string prop, bool value)
        {
            SerializedProperty p = so.FindProperty(prop);
            if (p != null) p.boolValue = value; else Debug.LogWarning($"[Lighthouse] URP property {prop} not found.");
        }
    }
}
