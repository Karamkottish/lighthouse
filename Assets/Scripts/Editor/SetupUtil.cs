using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lighthouse.EditorTools
{
    /// <summary>
    /// Helpers shared by the milestone setup menus: materials in the style-guide palette, primitives, colours.
    /// Each one does exactly what the equivalent Inspector clicks would do.
    /// </summary>
    internal static class SetupUtil
    {
        public const string MaterialsDir = "Assets/Materials";

        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;

        /// <summary>Create (or update) a URP/Lit material. Optional HDR emission for things that glow.</summary>
        public static Material LitMaterial(string name, string hex, float smoothness, string emissionHex = null, float emissionMultiplier = 1f, float metallic = 0f)
        {
            Material m = LoadOrCreateMaterial(name, "Universal Render Pipeline/Lit");
            m.SetColor("_BaseColor", Hex(hex));
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            if (emissionHex != null)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Hex(emissionHex) * emissionMultiplier); // HDR: > 1 crosses the bloom threshold
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                m.DisableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Same as choosing Surface Type Transparent (+ Additive or Alpha blending) in the URP material Inspector.</summary>
        public static void MakeTransparent(Material m, bool additive)
        {
            m.SetFloat("_Surface", 1f);                               // 0 Opaque, 1 Transparent
            m.SetFloat("_Blend", additive ? 2f : 0f);                 // 0 Alpha, 1 Premultiply, 2 Additive, 3 Multiply
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);                                // transparent things don't hide what's behind them
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        /// <summary>Unlit transparent material for particles and trails (rain, wakes).</summary>
        public static Material ParticleMaterial(string name, bool additive)
        {
            Material m = LoadOrCreateMaterial(name, "Universal Render Pipeline/Particles/Unlit");
            MakeTransparent(m, additive);
            m.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(m);
            return m;
        }

        public static Material LoadOrCreateMaterial(string name, string shaderName)
        {
            if (!AssetDatabase.IsValidFolder(MaterialsDir)) AssetDatabase.CreateFolder("Assets", "Materials");
            string path = $"{MaterialsDir}/{name}.mat";
            Shader shader = Shader.Find(shaderName);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != shader)
            {
                m.shader = shader;
            }
            return m;
        }

        /// <summary>Create a primitive as a child, with a palette material. Optionally rotated and without its collider.</summary>
        public static GameObject Prim(Transform parent, string name, PrimitiveType type, Vector3 localPos, Vector3 localScale,
                                      Material mat, Vector3? localEuler = null, bool keepCollider = true)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler ?? Vector3.zero);
            go.transform.localScale = localScale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        public static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{child}")) AssetDatabase.CreateFolder(parent, child);
        }
    }
}
