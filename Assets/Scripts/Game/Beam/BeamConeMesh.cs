using UnityEngine;

namespace Lighthouse.Game
{
    /// <summary>
    /// Builds the visible "light in the rain" cone procedurally: a unit cone (apex at the origin,
    /// axis +Z, length 1, base radius 1) plus a soft gradient texture that fades the beam out along its length.
    /// LighthouseBeam scales this transform to the real beam size every frame.
    ///
    /// Material setup (done in the editor, see the M1 doc): URP/Unlit, Surface Type Transparent,
    /// Blending Mode Additive, Render Face Both. Additive means light only ever brightens the scene,
    /// like real light scattering in rain. Since M7 the material uses the hand-written Lighthouse/BeamVolume shader
    /// (soft side edges, mist, rain streaks); it reads the same _BaseMap fade texture and _BaseColor set here.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class BeamConeMesh : MonoBehaviour
    {
        [SerializeField] int segments = 32;
        [SerializeField] int rings = 8;
        [Tooltip("Beam colour (palette beam.light). Multiplied by Intensity, so values above 1 are allowed.")]
        [SerializeField] Color beamColor = new Color32(0xFF, 0xE3, 0xA3, 0xFF);
        [SerializeField] float intensity = 1.6f;
        [Tooltip("Opacity near the lamp. Keep it low: additive layers add up quickly.")]
        [Range(0f, 1f)] [SerializeField] float baseAlpha = 0.12f;
        [Tooltip("How quickly the beam fades with distance. Higher = shorter visible beam.")]
        [SerializeField] float fadePower = 1.4f;

        Mesh mesh;
        Texture2D gradient;
        Material materialInstance;

        void Awake()
        {
            mesh = BuildUnitCone(segments, rings);
            GetComponent<MeshFilter>().sharedMesh = mesh;

            gradient = BuildFadeTexture(64, baseAlpha, fadePower);
            var meshRenderer = GetComponent<MeshRenderer>();
            materialInstance = meshRenderer.material; // per-object copy so we can set the texture
            materialInstance.SetTexture("_BaseMap", gradient);
            materialInstance.SetColor("_BaseColor", beamColor * intensity);
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
        }

        static Mesh BuildUnitCone(int segments, int rings)
        {
            // Grid of (rings+1) × (segments+1) vertices. The seam column is duplicated so UVs wrap cleanly.
            int cols = segments + 1;
            var vertices = new Vector3[(rings + 1) * cols];
            var uvs = new Vector2[vertices.Length];
            for (int r = 0; r <= rings; r++)
            {
                float z = (float)r / rings;          // 0 at the lamp, 1 at the far end
                for (int s = 0; s <= segments; s++)
                {
                    float a = (float)s / segments * Mathf.PI * 2f;
                    int i = r * cols + s;
                    vertices[i] = new Vector3(Mathf.Cos(a) * z, Mathf.Sin(a) * z, z); // radius grows linearly = cone
                    uvs[i] = new Vector2((float)s / segments, z);                     // v = distance along the beam
                }
            }

            var triangles = new int[rings * segments * 6];
            int t = 0;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a = r * cols + s, b = a + 1, c = a + cols, d = c + 1;
                    triangles[t++] = a; triangles[t++] = c; triangles[t++] = b;
                    triangles[t++] = b; triangles[t++] = c; triangles[t++] = d;
                }
            }

            var m = new Mesh { name = "BeamCone (generated)" };
            m.vertices = vertices;
            m.uv = uvs;
            m.triangles = triangles;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Texture2D BuildFadeTexture(int height, float baseAlpha, float fadePower)
        {
            // 2×N texture: only the vertical (v = along the beam) direction matters.
            var tex = new Texture2D(2, height, TextureFormat.RGBA32, false)
            {
                name = "BeamFade (generated)",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new Color[2 * height];
            for (int y = 0; y < height; y++)
            {
                float v = (float)y / (height - 1);
                float fadeIn = Mathf.SmoothStep(0f, 1f, v / 0.06f);       // no hard edge at the glass
                float fadeOut = Mathf.Pow(1f - v, fadePower);             // dies out towards the far end
                float alpha = baseAlpha * fadeIn * fadeOut;
                pixels[y * 2] = pixels[y * 2 + 1] = new Color(1f, 1f, 1f, alpha);
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        void OnDestroy()
        {
            // Runtime-created assets are not garbage-collected; free them explicitly.
            if (mesh != null) Destroy(mesh);
            if (gradient != null) Destroy(gradient);
            if (materialInstance != null) Destroy(materialInstance);
        }
    }
}
