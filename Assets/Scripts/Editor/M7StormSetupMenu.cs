using Lighthouse.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Lighthouse.EditorTools.SetupUtil;

namespace Lighthouse.EditorTools
{
    /// <summary>
    /// One-click setup for docs/06-m7-the-storm.md. Rebuilds everything up to Level 2 (so the scene is current), then:
    /// switches the beam cone to the Lighthouse/BeamVolume shader, creates the M_Lightning glow material, and adds a
    /// "Storm" object (StormDirector + LightningBoltView) inside "Level 2 - Night Watch", so it only runs at night.
    /// Menu: Lighthouse → M7 · The Storm.
    /// </summary>
    public static class M7StormSetupMenu
    {
        const string BeamMaterialPath = "Assets/Materials/M_BeamCone.mat";

        [MenuItem("Lighthouse/M7 · The Storm (weather + volumetric beam)", priority = 110)]
        static void BuildMenu() => Build(askToSave: true);

        internal static StormDirector Build(bool askToSave)
        {
            if (Shader.Find("Lighthouse/BeamVolume") == null || Shader.Find("Lighthouse/Glow") == null)
            {
                EditorUtility.DisplayDialog("Lighthouse",
                    "The M7 shaders (Assets/Shaders/BeamVolume.shader, Glow.shader) are missing or don't compile yet. " +
                    "Run the copy script, wait for Unity to import, and check the Console.", "OK");
                return null;
            }

            NightWatchDirector night = Level2SetupMenu.Build(askToSave);
            if (night == null) return null;
            Scene scene = SceneManager.GetActiveScene();

            // ---- 1. the volumetric beam: same mesh and texture, new shader ---------------------------------
            var beam = AssetDatabase.LoadAssetAtPath<Material>(BeamMaterialPath);
            if (beam != null)
            {
                beam.shader = Shader.Find("Lighthouse/BeamVolume");
                beam.renderQueue = -1;                      // use the shader's queue (Transparent)
                beam.SetFloat("_EdgeSoftness", 2.2f);
                beam.SetFloat("_CoreBoost", 0.8f);
                beam.SetFloat("_MistScale", 0.45f);
                beam.SetFloat("_MistStrength", 0.5f);
                beam.SetFloat("_RainStreaks", 0.9f);
                EditorUtility.SetDirty(beam);
            }
            else
            {
                Debug.LogWarning($"[Lighthouse] {BeamMaterialPath} not found: run M1 first.");
            }

            // ---- 2. lightning material (palette token lightning, ×6 for bloom) -----------------------------
            Material glow = LoadOrCreateMaterial("M_Lightning", "Lighthouse/Glow");
            glow.SetColor("_BaseColor", Hex("#C9D6FF") * 6f);
            EditorUtility.SetDirty(glow);

            // ---- 3. find what the storm drives ---------------------------------------------------------------
            TimeOfDay timeOfDay = null;
            ParticleSystem rain = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (timeOfDay == null) timeOfDay = root.GetComponentInChildren<TimeOfDay>(true);
                if (root.name == "Rain") rain = root.GetComponent<ParticleSystem>();
            }
            if (timeOfDay == null) Debug.LogWarning("[Lighthouse] No TimeOfDay found: run 'Ocean + Daylight' first. Flashes won't light the sky.");
            if (rain == null) Debug.LogWarning("[Lighthouse] No 'Rain' object found: run M1 first. The rain won't change with the storm.");

            // ---- 4. the Storm object, inside Level 2 (LevelManager switches it on with the night) -------------
            var stormGo = new GameObject("Storm");
            stormGo.transform.SetParent(night.transform, false);
            var boltGo = new GameObject("Lightning Bolt");
            boltGo.transform.SetParent(stormGo.transform, false);
            var bolt = boltGo.AddComponent<LightningBoltView>();
            var boltSo = new SerializedObject(bolt);
            boltSo.FindProperty("material").objectReferenceValue = glow;
            boltSo.ApplyModifiedPropertiesWithoutUndo();

            var storm = stormGo.AddComponent<StormDirector>();
            var so = new SerializedObject(storm);
            so.FindProperty("director").objectReferenceValue = night;
            so.FindProperty("timeOfDay").objectReferenceValue = timeOfDay;
            so.FindProperty("rain").objectReferenceValue = rain;
            so.FindProperty("bolt").objectReferenceValue = bolt;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = stormGo;
            Debug.Log("[Lighthouse] M7 storm ready. Play → Night Watch. Tip: select 'Storm' and use its context menu to jump to a stormy night.");
            return storm;
        }
    }
}
