using System.IO;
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
    /// One-click version of docs/ocean-and-daylight.md: replaces the flat Sea with the Gerstner-wave Ocean,
    /// adds the gradient sky, a Day post-processing profile and the TimeOfDay controller (set to Day),
    /// reframes the camera so the horizon shows, and rebuilds the ship prefab so wakes ride the waves.
    /// Menu: Lighthouse → Ocean + Daylight. Safe to re-run.
    /// </summary>
    public static class OceanSetupMenu
    {
        const string ScenePath = "Assets/Scenes/Bay.unity";
        const string DayProfilePath = "Assets/Settings/DayVolumeProfile.asset";
        const string NightProfilePath = "Assets/Settings/BayVolumeProfile.asset";

        [MenuItem("Lighthouse/Ocean + Daylight (waves, sky, day lighting)", priority = 60)]
        static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!File.Exists(ScenePath))
            {
                EditorUtility.DisplayDialog("Lighthouse", "Run 'Lighthouse → M1 · Do everything' first (the Bay scene is missing).", "OK");
                return;
            }
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            Shader oceanShader = Shader.Find("Lighthouse/Ocean");
            Shader skyShader = Shader.Find("Lighthouse/SkyGradient");
            if (oceanShader == null || skyShader == null || !oceanShader.isSupported)
            {
                EditorUtility.DisplayDialog("Lighthouse",
                    "The Lighthouse/Ocean or Lighthouse/SkyGradient shader is missing or failed to compile.\n" +
                    "Check the Console for 'Shader error' lines and send them to me.", "OK");
                return;
            }

            // The editor previews with the same quality level (URP asset) that the web build uses.
            QualitySettings.SetQualityLevel(0, true);

            Material ocean = LoadOrCreateMaterial("M_Ocean", "Lighthouse/Ocean");
            Material sky = LoadOrCreateMaterial("M_Sky", "Lighthouse/SkyGradient");
            VolumeProfile dayProfile = BuildDayProfile();
            var nightProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(NightProfilePath);

            // Replace the flat sea (and any previous ocean or environment controller).
            foreach (GameObject root in scene.GetRootGameObjects())
                if (root.name == "Sea" || root.name == "Ocean" || root.name == "Environment")
                    Object.DestroyImmediate(root);

            // ---- Ocean ----------------------------------------------------------------------
            var oceanGo = new GameObject("Ocean");
            oceanGo.AddComponent<MeshFilter>();
            var oceanRenderer = oceanGo.AddComponent<MeshRenderer>();
            oceanRenderer.sharedMaterial = ocean;
            oceanRenderer.shadowCastingMode = ShadowCastingMode.Off;
            oceanRenderer.receiveShadows = false;
            oceanGo.AddComponent<OceanSurface>();

            // ---- Camera: lower pitch so a band of sky shows above the sea ------------------------
            Camera cam = null;
            Volume volume = null;
            Light sunLight = null;
            GameObject rain = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (cam == null) cam = root.GetComponentInChildren<Camera>(true);
                if (volume == null) volume = root.GetComponentInChildren<Volume>(true);
                foreach (Light l in root.GetComponentsInChildren<Light>(true))
                    if (l.type == LightType.Directional) sunLight = l;
                if (root.name == "Rain") rain = root;
            }
            if (cam != null)
            {
                // Pitch 22° with a 50° vertical FOV: the top edge looks 3° ABOVE the horizon (a band of sky),
                // the bottom edge (47° down) still reaches z ≈ −17, so the harbor stays in frame.
                cam.transform.SetPositionAndRotation(new Vector3(0f, 20f, -36f), Quaternion.Euler(22f, 0f, 0f));
                cam.farClipPlane = 400f;
                var sway = cam.GetComponent<CameraSway>();
                if (sway != null) EditorUtility.SetDirty(sway); // CameraSway reads its base pose in Awake
            }
            if (sunLight != null) sunLight.name = "Sun / Moon";

            // ---- Environment controller (Day for now) ------------------------------------------
            var envGo = new GameObject("Environment");
            var tod = envGo.AddComponent<TimeOfDay>();
            var so = new SerializedObject(tod);
            so.FindProperty("mode").enumValueIndex = (int)TimeOfDay.Mode.Day;
            so.FindProperty("sun").objectReferenceValue = sunLight;
            so.FindProperty("volume").objectReferenceValue = volume;
            so.FindProperty("rain").objectReferenceValue = rain;
            so.FindProperty("oceanMaterial").objectReferenceValue = ocean;
            so.FindProperty("skyMaterial").objectReferenceValue = sky;
            so.FindProperty("day.volumeProfile").objectReferenceValue = dayProfile;
            so.FindProperty("night.volumeProfile").objectReferenceValue = nightProfile;
            so.ApplyModifiedPropertiesWithoutUndo();
            tod.Apply();

            // ---- Ships: rebuild the prefab so the wake rides the waves with the hull --------------
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (File.Exists("Assets/Prefabs/Ship.prefab")) M2SetupMenu.BuildShipsAndHarbor(askToSave: false);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = envGo;
            Debug.Log("[Lighthouse] Ocean + Daylight ready. Press Play. In Play mode, T toggles Day/Night; " +
                      "or change Mode on the Environment object.");
        }

        static VolumeProfile BuildDayProfile()
        {
            AssetDatabase.DeleteAsset(DayProfilePath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, DayProfilePath);

            var bloom = Add<Bloom>(profile);
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(0.35f);
            bloom.scatter.Override(0.6f);
            bloom.highQualityFiltering.Override(false);

            Add<Tonemapping>(profile).mode.Override(TonemappingMode.Neutral);

            var vignette = Add<Vignette>(profile);
            vignette.intensity.Override(0.18f);
            vignette.smoothness.Override(0.5f);

            var color = Add<ColorAdjustments>(profile);
            color.postExposure.Override(0f);
            color.contrast.Override(8f);
            color.saturation.Override(10f);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        static T Add<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T component = profile.Add<T>(false);
            component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }
    }
}
