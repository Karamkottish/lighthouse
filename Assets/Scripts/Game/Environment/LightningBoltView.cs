using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lighthouse.Game
{
    /// <summary>
    /// Draws a lightning bolt (the main channel plus its branches, from Core.LightningBolt) with LineRenderers and the
    /// additive Lighthouse/Glow material. The bolt's brightness follows the flash envelope every frame.
    /// LineRenderer vertex colours are clamped to 0..1, so the HDR brightness that makes bloom happen goes through a
    /// MaterialPropertyBlock instead (per-renderer material values without creating material copies).
    /// </summary>
    public sealed class LightningBoltView : MonoBehaviour
    {
        [SerializeField] Material material;
        [Tooltip("Palette token lightning.")]
        [SerializeField] Color color = new Color32(0xC9, 0xD6, 0xFF, 0xFF);
        [Tooltip("HDR multiplier at full brightness. Above 1 crosses the bloom threshold.")]
        [SerializeField] float intensity = 7f;
        [SerializeField] float mainWidth = 0.55f;
        [SerializeField] float branchWidth = 0.22f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        readonly List<LineRenderer> lines = new List<LineRenderer>();
        MaterialPropertyBlock block;
        int used;

        public void Show(List<System.Numerics.Vector3[]> channels)
        {
            Hide();
            for (int c = 0; c < channels.Count; c++)
            {
                System.Numerics.Vector3[] pts = channels[c];
                LineRenderer lr = Line(c);
                lr.positionCount = pts.Length;
                for (int i = 0; i < pts.Length; i++) lr.SetPosition(i, new Vector3(pts[i].X, pts[i].Y, pts[i].Z));
                bool main = c == 0;
                lr.widthMultiplier = main ? mainWidth : branchWidth;
                // Branches fade towards their tips (vertex alpha), the main channel stays bright to the sea.
                lr.startColor = Color.white;
                lr.endColor = main ? Color.white : new Color(1f, 1f, 1f, 0.15f);
                lr.enabled = true;
            }
            used = channels.Count;
            SetBrightness(1f);
        }

        public void SetBrightness(float b)
        {
            if (used == 0) return;
            if (b <= 0.01f)
            {
                Hide();
                return;
            }
            block ??= new MaterialPropertyBlock();
            Color c = color * (intensity * b);
            c.a = 1f;
            block.SetColor(BaseColorId, c);
            for (int i = 0; i < used; i++) lines[i].SetPropertyBlock(block);
        }

        public void Hide()
        {
            for (int i = 0; i < lines.Count; i++) lines[i].enabled = false;
            used = 0;
        }

        LineRenderer Line(int index)
        {
            while (lines.Count <= index)
            {
                var go = new GameObject($"Bolt channel {lines.Count}");
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.sharedMaterial = material;
                lr.alignment = LineAlignment.View;          // always face the camera, like a ribbon
                lr.textureMode = LineTextureMode.Stretch;   // uv.y runs across the line: the shader's soft core
                lr.numCapVertices = 2;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.enabled = false;
                lines.Add(lr);
            }
            return lines[index];
        }
    }
}
