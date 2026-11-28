using Lighthouse.Core;
using UnityEngine;

namespace Lighthouse.Game
{
    /// <summary>
    /// The player's only tool: aims and focuses the lighthouse beam.
    /// Lives on the "LampHead" pivot. It rotates the pivot around Y (yaw), and tilts and scales
    /// its two children: the real Spot Light (lights the sea) and the fake volumetric cone (what you see in the air).
    /// Maths lives in Lighthouse.Core.BeamMath; this class only connects input → maths → scene.
    /// </summary>
    public sealed class LighthouseBeam : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Camera used to turn the mouse / finger position into a point on the sea. Defaults to Camera.main.")]
        [SerializeField] Camera viewCamera;
        [SerializeField] Light beamLight;
        [Tooltip("Transform of the BeamCone object (has BeamConeMesh).")]
        [SerializeField] Transform beamCone;

        [Header("Aiming")]
        [Tooltip("Exponential smoothing rate, 1/s. 8 ≈ settles in 0.3–0.4 s: heavy but responsive.")]
        [SerializeField] float turnSharpness = 8f;
        [Tooltip("Degrees per second when turning with keys or a stick.")]
        [SerializeField] float keyTurnSpeed = 90f;
        [SerializeField] float seaLevel = 0f;
        [Tooltip("Ignore pointer positions closer than this to the tower (aiming at your own feet is jittery).")]
        [SerializeField] float minAimDistance = 3f;

        [Header("Focus (constant light budget, formula 4)")]
        [SerializeField] float minSpread = 20f;
        [SerializeField] float maxSpread = 70f;
        [SerializeField] float startSpread = 40f;
        [Tooltip("Degrees per second when focusing with W/S or triggers.")]
        [SerializeField] float focusSpeed = 40f;
        [Tooltip("Degrees per scroll-wheel notch.")]
        [SerializeField] float scrollStep = 5f;
        [Tooltip("Lit area in square units. 280 → reach 40 at 20°, 28 at 40°, 21 at 70°.")]
        [SerializeField] float lightBudget = 280f;

        [Header("Look")]
        [Tooltip("Brightness at the far end of the beam (formula 5). Raise if the sea looks too dark.")]
        [SerializeField] float endBrightness = 0.5f;
        [Tooltip("The spot light's centre lands at this fraction of the reach.")]
        [Range(0.3f, 1f)] [SerializeField] float lightAimFraction = 0.65f;
        [Tooltip("Vertical / horizontal size of the visible cone. < 1 makes a flatter, fan-like beam.")]
        [Range(0.1f, 1f)] [SerializeField] float coneFlatten = 0.35f;
        [SerializeField] bool showDebug = true;

        BeamInput input;
        float yaw;
        float targetYaw;
        float spread;
        bool aimWithPointer; // becomes true the first time the mouse/finger actually moves

        // ---- Read-only state for other systems (ships will ask "am I lit?" in M4) -------
        /// <summary>Lit area (u²). The Fresnel lens upgrade raises it: same spread, longer reach (formula 4).</summary>
        public float LightBudget
        {
            get => lightBudget;
            set => lightBudget = Mathf.Max(1f, value);
        }

        public float Yaw => yaw;
        public float Spread => spread;

        /// <summary>M8: focus as 0 (widest, nearest) … 1 (narrowest, furthest). Drives and follows the touch slider.</summary>
        public float Focus01 => Mathf.InverseLerp(maxSpread, minSpread, spread);
        public void SetFocus01(float t) => spread = Mathf.Lerp(maxSpread, minSpread, Mathf.Clamp01(t));
        public float Reach { get; private set; }
        public Vector3 Origin => transform.position;
        public Vector3 Direction => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;

        void Awake()
        {
            if (viewCamera == null) viewCamera = Camera.main;
            spread = Mathf.Clamp(startSpread, minSpread, maxSpread);
            yaw = targetYaw = transform.eulerAngles.y;
        }

        void OnEnable() => input = new BeamInput();

        void OnDisable()
        {
            input?.Dispose();
            input = null;
        }

        void Update()
        {
            // The beam is about feel, not physics, so it runs per rendered frame with Time.deltaTime.
            float dt = Time.deltaTime;
            BeamInputFrame frame = input.Read();
            if (Time.timeScale == 0f) return;   // paused (shop or settings open): the beam waits too
            // M8: a finger or mouse on a button / slider must not also swing the beam.
            bool overUi = frame.HasPointer && UiPointer.IsOver(frame.PointerPosition);

            UpdateAim(frame, overUi, dt);
            UpdateFocus(frame, overUi, dt);
            ApplyToScene();

            if (showDebug) DrawDebugSector();
        }

        void UpdateAim(in BeamInputFrame frame, bool overUi, float dt)
        {
            float speed = GameSettingsService.Current.TurnSpeed;    // M8 setting: 0.5× … 2×
            float sharpness = turnSharpness * speed;
            // Keys/stick take over while held; moving the mouse (or touching) hands control back to the pointer.
            if (Mathf.Abs(frame.Turn) > 0.01f)
            {
                aimWithPointer = false;
                // Keep the target a constant lead L ahead of the current yaw. With smoothing rate s, the yaw then
                // moves at ≈ s·L degrees/second, so L = keyTurnSpeed / s gives exactly keyTurnSpeed °/s.
                targetYaw = yaw + frame.Turn * keyTurnSpeed * speed / sharpness;
            }
            else if (frame.PointerMoved && !overUi)
            {
                aimWithPointer = true;
            }

            if (aimWithPointer && frame.HasPointer && !overUi && viewCamera != null)
            {
                Ray ray = viewCamera.ScreenPointToRay(frame.PointerPosition);
                if (BeamMath.TryIntersectHorizontalPlane(
                        ray.origin.x, ray.origin.y, ray.origin.z,
                        ray.direction.x, ray.direction.y, ray.direction.z,
                        seaLevel, out float hitX, out float hitZ))
                {
                    float dx = hitX - transform.position.x;
                    float dz = hitZ - transform.position.z;
                    if (dx * dx + dz * dz > minAimDistance * minAimDistance)
                        targetYaw = BeamMath.BearingDeg(dx, dz);
                }
            }

            yaw = Mathf.Repeat(BeamMath.SmoothAngle(yaw, targetYaw, sharpness, dt), 360f);
        }

        void UpdateFocus(in BeamInputFrame frame, bool overUi, float dt)
        {
            // Positive focus (W / scroll up) narrows the beam, which by formula 4 makes it reach further.
            spread -= frame.Focus * focusSpeed * dt;
            int scroll = overUi ? 0 : GameSettingsService.Current.InvertScroll ? -frame.ScrollSteps : frame.ScrollSteps;
            spread -= scroll * scrollStep;
            spread = Mathf.Clamp(spread, minSpread, maxSpread);
            Reach = BeamMath.ReachForSpread(spread, lightBudget);
        }

        void ApplyToScene()
        {
            // World-space yaw only: the lamp head never tilts, its children do.
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            float h = Mathf.Max(transform.position.y - seaLevel, 0.1f);
            float slant = Mathf.Sqrt(Reach * Reach + h * h); // lamp → far end of the beam

            if (beamLight != null)
            {
                float lightPitch = BeamMath.PitchToHit(h, Reach * lightAimFraction);
                beamLight.transform.localRotation = Quaternion.Euler(lightPitch, 0f, 0f); // +X pitch = nose down
                beamLight.spotAngle = spread;                 // full cone angle
                beamLight.innerSpotAngle = spread * 0.55f;    // soft edge
                beamLight.range = slant * 1.15f;
                beamLight.intensity = BeamMath.IntensityForReach(Reach, h, endBrightness);
            }

            if (beamCone != null)
            {
                float conePitch = BeamMath.PitchToHit(h, Reach);
                float radius = slant * Mathf.Tan(spread * 0.5f * Mathf.Deg2Rad);
                beamCone.localRotation = Quaternion.Euler(conePitch, 0f, 0f);
                // The cone mesh is a unit cone (length 1 along +Z, base radius 1), so scale = real size.
                beamCone.localScale = new Vector3(radius, radius * coneFlatten, slant);
            }
        }

        void DrawDebugSector()
        {
            // The gameplay "lit" area on the sea (used in M4). Scene view, or Game view with Gizmos on.
            Vector3 o = new Vector3(transform.position.x, seaLevel + 0.05f, transform.position.z);
            Vector3 left = Quaternion.Euler(0f, yaw - spread * 0.5f, 0f) * Vector3.forward * Reach;
            Vector3 right = Quaternion.Euler(0f, yaw + spread * 0.5f, 0f) * Vector3.forward * Reach;
            Debug.DrawLine(o, o + left, Color.yellow);
            Debug.DrawLine(o, o + right, Color.yellow);
            Debug.DrawLine(o + left, o + Direction * Reach, Color.yellow);
            Debug.DrawLine(o + Direction * Reach, o + right, Color.yellow);
        }
    }
}
