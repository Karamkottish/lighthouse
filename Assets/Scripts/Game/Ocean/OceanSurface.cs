using System;
using Lighthouse.Core;
using UnityEngine;

namespace Lighthouse.Game
{
    /// <summary>
    /// The ocean: builds a dense procedural grid mesh, sends the wave settings to the Ocean shader, and lets
    /// gameplay code ask "how high is the water here, right now?" with the SAME maths (Lighthouse.Core.OceanMath).
    /// ExecuteAlways: the mesh and the waves also show in the Scene view (turn on "Always Refresh" to animate).
    /// Runs early (execution order −100) so the wave clock is updated before ships sample it each frame.
    /// </summary>
    [ExecuteAlways]
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class OceanSurface : MonoBehaviour
    {
        [Serializable]
        public struct WaveSettings
        {
            [Tooltip("Direction the wave TRAVELS, as a bearing (0 = north, 90 = east). 200 ≈ towards the harbor.")]
            public float bearing;
            [Tooltip("Crest-to-crest distance in units. Longer waves are also faster (c = √(g·L / 2π)).")]
            public float wavelength;
            [Tooltip("0 = flat, 1 = sharpest possible crest. Keep the SUM over all waves below 1, or crests loop over.")]
            [Range(0f, 1f)] public float steepness;

            public WaveSettings(float bearing, float wavelength, float steepness)
            {
                this.bearing = bearing;
                this.wavelength = wavelength;
                this.steepness = steepness;
            }
        }

        const int WaveCount = 4; // the shader has exactly 4 wave slots

        [Header("Waves (Gerstner): a calm bay with a gentle swell from the north-east")]
        [SerializeField] WaveSettings[] waves =
        {
            new WaveSettings(200f, 16f, 0.12f),  // main swell
            new WaveSettings(235f, 10f, 0.10f),
            new WaveSettings(170f, 6f, 0.08f),
            new WaveSettings(255f, 3.5f, 0.06f), // short chop
        };
        [Tooltip("Multiplies every steepness. 0 = mirror-flat, 1 = default, 1.8 = storm (M7).")]
        [Range(0f, 2f)] [SerializeField] float waveScale = 1f;

        [Header("Mesh (dense near the lighthouse, coarse far away: formula 8)")]
        [SerializeField] float halfWidth = 150f;
        [SerializeField] float nearZ = -80f;
        [SerializeField] float farZ = 250f;
        [Range(32, 220)] [SerializeField] int cells = 180;
        [Tooltip("Share of linear spacing. Lower = more detail in the middle, coarser edges.")]
        [Range(0.1f, 1f)] [SerializeField] float centerDensity = 0.35f;

        [Header("Shore foam ring around the island")]
        [SerializeField] Vector2 shoreCenter = Vector2.zero;
        [SerializeField] float shoreRadius = 4.6f;
        [SerializeField] float shoreWidth = 1.6f;

        static readonly int OceanTimeId = Shader.PropertyToID("_OceanTime");
        static readonly int[] WaveIds =
        {
            Shader.PropertyToID("_WaveA"), Shader.PropertyToID("_WaveB"),
            Shader.PropertyToID("_WaveC"), Shader.PropertyToID("_WaveD"),
        };
        static readonly int WaveScaleId = Shader.PropertyToID("_WaveScale");
        static readonly int AmplitudeSumId = Shader.PropertyToID("_AmplitudeSum");
        static readonly int ShoreFoamId = Shader.PropertyToID("_ShoreFoam");

        readonly GerstnerWave[] core = new GerstnerWave[WaveCount];
        Mesh mesh;
        bool dirty = true;

        /// <summary>The ocean in the current scene (there is only one).</summary>
        public static OceanSurface Active { get; private set; }

        /// <summary>The wave clock shared with the shader (seconds).</summary>
        public float CurrentTime { get; private set; }

        /// <summary>
        /// M11: mesh resolution (cells per side). Graphics: Low uses fewer: (cells + 1)² vertices, so 108 instead of 180
        /// is 11.9k vertices instead of 32.8k. The waves are identical (the shader and HeightAt don't depend on the mesh).
        /// </summary>
        public int Cells
        {
            get => cells;
            set
            {
                int c = Mathf.Clamp(value, 32, 220);
                if (c == cells) return;
                cells = c;
                dirty = true;
            }
        }

        public float WaveScale
        {
            get => waveScale;
            set { waveScale = Mathf.Clamp(value, 0f, 2f); dirty = true; }
        }

        /// <summary>
        /// M7: the surface current (world velocity of the water itself, m/s, y = 0). Zero on a calm day; the storm sets it.
        /// Ships feel it through their water drag (ShipController), captains lean into it (crab angle).
        /// </summary>
        public Vector3 Current { get; set; }

        /// <summary>Water height (y) at a world position, right now. Same maths as the shader.</summary>
        public float HeightAt(float x, float z) => OceanMath.HeightAt(core, WaveCount, waveScale, x, z, CurrentTime);
        public float HeightAt(Vector3 p) => HeightAt(p.x, p.z);

        void OnEnable()
        {
            Active = this;
            BuildMesh();
            PushWaves();
        }

        void OnDisable()
        {
            if (Active == this) Active = null;
            if (mesh != null)
            {
                if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
                mesh = null;
            }
        }

        void OnValidate() => dirty = true; // Inspector edit → re-send to the shader on the next Update

        void Update()
        {
            CurrentTime = Application.isPlaying ? Time.timeSinceLevelLoad : (float)(Time.realtimeSinceStartupAsDouble % 3600.0);
            Shader.SetGlobalFloat(OceanTimeId, CurrentTime);
            if (dirty)
            {
                PushWaves();
                if (mesh == null || mesh.vertexCount != (cells + 1) * (cells + 1)) BuildMesh();
            }
        }

        void PushWaves()
        {
            dirty = false;
            int n = Mathf.Min(WaveCount, waves != null ? waves.Length : 0);
            for (int i = 0; i < WaveCount; i++)
            {
                WaveSettings w = i < n ? waves[i] : new WaveSettings(0f, 10f, 0f);
                core[i] = new GerstnerWave(w.bearing, w.wavelength, w.steepness);
            }

            Material mat = GetComponent<MeshRenderer>().sharedMaterial;
            if (mat == null) return;
            for (int i = 0; i < WaveCount; i++)
                mat.SetVector(WaveIds[i], new Vector4(core[i].DirX, core[i].DirZ, core[i].Steepness, core[i].Wavelength));
            mat.SetFloat(WaveScaleId, waveScale);
            mat.SetFloat(AmplitudeSumId, OceanMath.AmplitudeSum(core, WaveCount, waveScale));
            mat.SetVector(ShoreFoamId, new Vector4(shoreCenter.x, shoreCenter.y, shoreRadius, shoreWidth));
        }

        void BuildMesh()
        {
            int n = cells + 1;
            var vertices = new Vector3[n * n];
            for (int iz = 0; iz < n; iz++)
            {
                float sz = iz / (float)cells * 2f - 1f;                    // −1 … 1
                float z = sz < 0f ? OceanMath.Warp(sz, -nearZ, centerDensity) : OceanMath.Warp(sz, farZ, centerDensity);
                for (int ix = 0; ix < n; ix++)
                {
                    float sx = ix / (float)cells * 2f - 1f;
                    vertices[iz * n + ix] = new Vector3(OceanMath.Warp(sx, halfWidth, centerDensity), 0f, z);
                }
            }

            var triangles = new int[cells * cells * 6];
            int t = 0;
            for (int iz = 0; iz < cells; iz++)
            {
                for (int ix = 0; ix < cells; ix++)
                {
                    int a = iz * n + ix, b = a + 1, c = a + n, d = c + 1;
                    triangles[t++] = a; triangles[t++] = c; triangles[t++] = b;   // clockwise seen from above = faces up
                    triangles[t++] = b; triangles[t++] = c; triangles[t++] = d;
                }
            }

            if (mesh == null) mesh = new Mesh { name = "Ocean (generated)", hideFlags = HideFlags.DontSave };
            mesh.Clear();
            mesh.indexFormat = vertices.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            var normals = new Vector3[vertices.Length];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;   // the shader computes real normals
            mesh.normals = normals;
            // The GPU moves vertices up to ~1 unit; grow the bounds so the mesh isn't culled at the edges of the view.
            mesh.bounds = new Bounds(new Vector3(0f, 0f, (nearZ + farZ) * 0.5f),
                                     new Vector3(halfWidth * 2f + 4f, 6f, farZ - nearZ + 4f));
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }
    }
}
