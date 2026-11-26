using System.Collections.Generic;
using Lighthouse.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lighthouse.Game
{
    /// <summary>
    /// Turns engine-free MeshData (System.Numerics, built in Lighthouse.Core) into Unity meshes and GameObjects.
    /// One sub-mesh per paint slot → one material each.
    /// </summary>
    public static class ShipModelBuilder
    {
        public static Mesh ToMesh(MeshData data, ShipMaterialSet set, out Material[] materials, string name = "Ship (generated)")
        {
            var vertices = new Vector3[data.Vertices.Count];
            for (int i = 0; i < vertices.Length; i++)
            {
                System.Numerics.Vector3 v = data.Vertices[i];
                vertices[i] = new Vector3(v.X, v.Y, v.Z);   // same axes in both libraries: +X right, +Y up, +Z forward
            }

            var mesh = new Mesh { name = name };
            mesh.indexFormat = vertices.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.subMeshCount = data.Triangles.Count;
            materials = new Material[data.Triangles.Count];
            int k = 0;
            foreach (KeyValuePair<ShipPaint, List<int>> pair in data.Triangles)
            {
                mesh.SetTriangles(pair.Value, k, false);
                materials[k] = set != null ? set.Get(pair.Key) : null;
                k++;
            }
            // Shared vertices (the hull) become smooth; boxes have their own vertices per face, so they stay crisp.
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static GameObject Create(Transform parent, string name, MeshData data, ShipMaterialSet set, bool castShadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Mesh mesh = ToMesh(data, set, out Material[] materials, name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            go.AddComponent<OwnedMesh>().Mesh = mesh;
            return go;
        }

        /// <summary>
        /// Replaces the prefab's placeholder primitives with a realistic model of this ship type, resizes the collider,
        /// and tunes handling (big ships turn slower) and wave sampling to the hull's real size.
        /// </summary>
        public static void Dress(Component identity, ShipType type, int seed, ShipMaterialSet set)
        {
            Transform root = identity.transform;
            Transform visual = root.Find("Visual");
            ShipTypeInfo handling = ShipTypeInfo.Get(type);
            identity.GetComponent<ShipController>().SetHandling(handling.TurnRate, handling.Thrust);
            // Without a material set (only the Level 1 menu was run) keep the placeholder shapes rather than pink meshes.
            if (visual == null || set == null) return;

            foreach (string placeholder in new[] { "Hull", "Bow", "Cabin", "Mast", "Sail", "Lantern" })
            {
                Transform t = visual.Find(placeholder);
                if (t != null) t.gameObject.SetActive(false);
            }

            ShipModelData model = ShipBlueprints.Build(type, seed);
            GameObject body = Create(visual, "Model", model.Body, set);
            if (model.Radar != null)
            {
                GameObject radar = Create(body.transform, "Radar", model.Radar, set, castShadows: false);
                radar.transform.localPosition = new Vector3(model.RadarPivot.X, model.RadarPivot.Y, model.RadarPivot.Z);
                radar.AddComponent<Spinner>();
            }

            var box = root.GetComponent<BoxCollider>();
            if (box != null)
            {
                box.size = new Vector3(model.Beam, 0.9f, model.Length);
                box.center = new Vector3(0f, 0.3f, 0f);
            }

            Transform wake = visual.Find("Wake");
            if (wake != null) wake.localPosition = new Vector3(0f, 0.05f, model.WakePoint.Z);

            var bob = visual.GetComponent<ShipBob>();
            if (bob != null)
            {
                bob.SetHullSize(model.Length, model.Beam);
                bob.SetDraft(0f);   // the model's waterline is already at y = 0
            }
        }
    }

    /// <summary>Destroys a runtime-generated mesh together with its GameObject (Unity doesn't garbage-collect meshes).</summary>
    public sealed class OwnedMesh : MonoBehaviour
    {
        public Mesh Mesh { get; set; }

        void OnDestroy()
        {
            if (Mesh == null) return;
            if (Application.isPlaying) Destroy(Mesh); else DestroyImmediate(Mesh);
        }
    }

    /// <summary>Spins a radar antenna (or anything else) around its local Y axis.</summary>
    public sealed class Spinner : MonoBehaviour
    {
        [SerializeField] float degreesPerSecond = 120f;
        float offset;

        void Awake() => offset = Random.value * 360f;

        void Update() => transform.localRotation = Quaternion.Euler(0f, offset + Time.time * degreesPerSecond, 0f);
    }
}
