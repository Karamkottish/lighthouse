using Lighthouse.Core;
using UnityEngine;

namespace Lighthouse.Game
{
    public enum ClearanceState { Approaching, Waiting, Departing }

    /// <summary>
    /// Who this ship is (its papers) and where it is in the clearance process.
    /// Added to a ship by the ClearanceDirector when it spawns. Also owns the captain's portrait texture,
    /// and swaps the prefab's placeholder shapes for a realistic procedural model of its type.
    /// </summary>
    [RequireComponent(typeof(ShipController))]
    public sealed class ShipIdentity : MonoBehaviour
    {
        public ShipProfile Profile { get; private set; }
        public ShipController Ship { get; private set; }
        public Texture2D Portrait { get; private set; }
        public ClearanceState State { get; set; } = ClearanceState.Approaching;
        public int Anchorage { get; set; } = -1;
        public float WaitTime { get; set; }
        public Vector3 DepartureEnd { get; set; }

        public void Init(ShipProfile profile, ShipMaterialSet materials)
        {
            Profile = profile;
            Ship = GetComponent<ShipController>();
            name = profile.ShipName;

            // Portrait: pure C# pixels (Lighthouse.Core) → a GPU texture.
            const int size = 128;
            byte[] pixels = PortraitGenerator.Render(PortraitSpec.FromSeed(profile.Captain.PortraitSeed, profile.Captain.Age), size);
            Portrait = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = $"Portrait {profile.Captain.FullName}",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            Portrait.LoadRawTextureData(pixels);
            Portrait.Apply(false, true);

            ShipModelBuilder.Dress(this, profile.Type, profile.Id * 7919 + profile.Captain.PortraitSeed, materials);
        }

        void OnDestroy()
        {
            if (Portrait != null) Destroy(Portrait);
        }
    }
}
