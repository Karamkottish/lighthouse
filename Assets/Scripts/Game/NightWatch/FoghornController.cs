using System;
using Lighthouse.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Lighthouse.Game
{
    /// <summary>
    /// M8: the keeper's second tool. Space / gamepad A / the HORN button sounds the foghorn (Core.FoghornModel):
    /// a calm-coloured ring spreads from the lighthouse across the waves, and each crew it passes loses some panic
    /// (more when close). 12 s cooldown. The ring is a LineRenderer whose points sit ON the waves: every frame each
    /// point asks OceanSurface.HeightAt, the CPU twin of the wave shader (ocean-and-daylight.md), so it never clips.
    /// Lives in "Level 2 - Night Watch", at the lighthouse (world origin).
    /// </summary>
    public sealed class FoghornController : MonoBehaviour
    {
        [SerializeField] NightWatchDirector director;
        [Tooltip("Additive glow material (Lighthouse/Glow): M_Calm.")]
        [SerializeField] Material ringMaterial;
        [Tooltip("Palette token calm.")]
        [SerializeField] Color ringColor = new Color32(0x7F, 0xE3, 0xFF, 0xFF);
        [SerializeField] float ringIntensity = 2.5f;
        [SerializeField] int segments = 96;
        [Tooltip("Height above the wave surface, so the ring isn't half under water.")]
        [SerializeField] float lift = 0.18f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        readonly FoghornModel model = new FoghornModel();
        InputAction hornAction;
        LineRenderer ring;
        MaterialPropertyBlock block;
        CameraSway sway;

        public bool Ready => model.Ready;
        public float Charge01 => model.Charge01;
        /// <summary>Raised when the horn sounds. M9 plays the long low note here.</summary>
        public event Action Sounded;
        /// <summary>Raised for each ship the ring reaches, with the panic it removed (for UI feedback).</summary>
        public event Action<NightShip, float> ShipCalmed;

        void OnEnable()
        {
            hornAction = new InputAction("Foghorn", InputActionType.Button);
            hornAction.AddBinding("<Keyboard>/space");
            hornAction.AddBinding("<Gamepad>/buttonSouth");
            hornAction.Enable();
            if (ring == null) ring = BuildRing();
            ring.enabled = false;
        }

        void OnDisable()
        {
            hornAction?.Dispose();
            hornAction = null;
        }

        /// <summary>Sound the horn (from the key, the gamepad or the HUD button). False while recharging or paused.</summary>
        public bool Sound()
        {
            if (director == null || !director.NightRunning || Time.timeScale == 0f) return false;
            if (!model.Sound()) return false;
            if (sway == null && Camera.main != null) sway = Camera.main.GetComponent<CameraSway>();
            if (sway != null) sway.AddTrauma(0.12f);   // a low rumble you feel more than see
            Sounded?.Invoke();
            return true;
        }

        void Update()
        {
            if (hornAction != null && hornAction.WasPressedThisFrame()) Sound();

            model.Tick(Time.deltaTime);
            if (model.RingActive && director != null)
            {
                Vector3 origin = transform.position;
                foreach (NightShip ship in director.Ships)
                {
                    if (ship == null || ship.State != NightShipState.Sailing || ship.Brain == null) continue;
                    Vector3 p = ship.transform.position;
                    float d = Mathf.Sqrt((p.x - origin.x) * (p.x - origin.x) + (p.z - origin.z) * (p.z - origin.z));
                    if (!model.Crossed(d)) continue;   // formula 1: true once, the moment the ring's front passes the ship
                    float calm = model.CalmAt(d);       // formula 2
                    ship.Brain.Panic.Calm(calm);
                    ShipCalmed?.Invoke(ship, calm);
                }
            }
            DrawRing();
        }

        void DrawRing()
        {
            if (!model.RingActive || model.Radius < 0.5f)
            {
                ring.enabled = false;
                return;
            }
            ring.enabled = true;
            float r = model.Radius;
            float k = model.RingProgress;
            Vector3 o = transform.position;
            OceanSurface ocean = OceanSurface.Active;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                float x = o.x + r * Mathf.Sin(a), z = o.z + r * Mathf.Cos(a);
                float y = (ocean != null ? ocean.HeightAt(x, z) : 0f) + lift;
                ring.SetPosition(i, new Vector3(x, y, z));
            }
            // Thick and bright as it leaves the tower, thin and faint as it reaches the edge of the bay.
            ring.widthMultiplier = Mathf.Lerp(0.7f, 0.15f, k);
            float fade = (1f - k) * (1f - k);
            block ??= new MaterialPropertyBlock();
            Color c = ringColor * (ringIntensity * fade);
            c.a = 1f;
            block.SetColor(BaseColorId, c);
            ring.SetPropertyBlock(block);
        }

        LineRenderer BuildRing()
        {
            var go = new GameObject("Foghorn ring");
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = true;
            lr.positionCount = segments;
            lr.sharedMaterial = ringMaterial;
            lr.alignment = LineAlignment.View;
            lr.textureMode = LineTextureMode.Stretch;
            lr.numCornerVertices = 0;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.startColor = lr.endColor = Color.white;
            return lr;
        }
    }
}
