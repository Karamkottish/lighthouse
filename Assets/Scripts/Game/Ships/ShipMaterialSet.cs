using System;
using Lighthouse.Core;
using UnityEngine;

namespace Lighthouse.Game
{
    /// <summary>
    /// One material per paint slot (Lighthouse.Core.ShipPaint). Built by the setup menu in the style-guide palette.
    /// Procedural ship meshes use one sub-mesh per paint, so a whole ship costs only a handful of draw calls.
    /// </summary>
    public sealed class ShipMaterialSet : MonoBehaviour
    {
        [Tooltip("Indexed by ShipPaint (the enum order).")]
        [SerializeField] Material[] materials = Array.Empty<Material>();

        public Material Get(ShipPaint paint)
        {
            int i = (int)paint;
            return i < materials.Length && materials[i] != null ? materials[i] : (materials.Length > 0 ? materials[0] : null);
        }

        public static int SlotCount => Enum.GetValues(typeof(ShipPaint)).Length;
    }
}
