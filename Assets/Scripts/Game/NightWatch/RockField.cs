using System.Collections;
using System.Collections.Generic;
using Lighthouse.Core;
using UnityEngine;

namespace Lighthouse.Game
{
    /// <summary>Marks a collider that wrecks a ship on contact (rocks, the island, its boulders).</summary>
    public sealed class WreckHazard : MonoBehaviour { }

    /// <summary>
    /// The night's rocks: low-poly meshes from Lighthouse.Core.RockMesh with sphere colliders.
    /// Rebuilt every night from a seed. A rock "glints" (a brief cold flash) when a captain notices it in your beam.
    /// </summary>
    public sealed class RockField : MonoBehaviour
    {
        [SerializeField] Color glintColor = new Color(0.62f, 0.85f, 1f);
        [SerializeField] float glintStrength = 1.6f;
        [SerializeField] float glintSeconds = 0.6f;
        [SerializeField] float glintCooldown = 1.5f;

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        readonly List<Renderer> renderers = new List<Renderer>();
        readonly Dictionary<int, float> lastGlint = new Dictionary<int, float>();
        MaterialPropertyBlock block;

        public void Build(IReadOnlyList<RockSpec> rocks, ShipMaterialSet materials)
        {
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            renderers.Clear();
            lastGlint.Clear();

            for (int i = 0; i < rocks.Count; i++)
            {
                RockSpec r = rocks[i];
                GameObject go = ShipModelBuilder.Create(transform, $"Rock {i}", RockMesh.Build(r.Seed, r.Radius), materials);
                go.transform.position = new Vector3(r.X, 0f, r.Z);
                var col = go.AddComponent<SphereCollider>();
                col.radius = r.Radius * 0.95f;
                go.AddComponent<WreckHazard>();
                renderers.Add(go.GetComponent<Renderer>());
            }
        }

        /// <summary>Called when a captain registers rock <paramref name="id"/> thanks to the beam.</summary>
        public void Glint(int id)
        {
            if (id < 0 || id >= renderers.Count) return;
            if (lastGlint.TryGetValue(id, out float t) && Time.time - t < glintCooldown) return;
            lastGlint[id] = Time.time;
            StartCoroutine(GlintRoutine(renderers[id]));
        }

        IEnumerator GlintRoutine(Renderer r)
        {
            block ??= new MaterialPropertyBlock();
            for (float t = 0f; t < glintSeconds; t += Time.deltaTime)
            {
                if (r == null) yield break;
                float k = 1f - t / glintSeconds;
                r.GetPropertyBlock(block);
                block.SetColor(EmissionId, glintColor * (glintStrength * k * k));
                r.SetPropertyBlock(block);
                yield return null;
            }
            if (r == null) yield break;
            r.GetPropertyBlock(block);
            block.SetColor(EmissionId, Color.black);
            r.SetPropertyBlock(block);
        }
    }
}
