using UnityEngine;

namespace Lighthouse.Game
{
    /// <summary>
    /// Keeps the bay in view on any screen shape (docs/08, formula 4). Unity's Field of View is VERTICAL, so a narrow
    /// screen (a phone held upright) would see a thin slice of the bay. We keep the HORIZONTAL view of the 16:9 design
    /// instead, by widening the vertical FOV, up to a cap so portrait phones don't get a fish-eye.
    /// Wider screens (21:9, phones in landscape) keep the design FOV and simply see a little more to the sides.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraFit : MonoBehaviour
    {
        [Tooltip("Aspect ratio the scene was designed for.")]
        [SerializeField] float designAspect = 16f / 9f;
        [Tooltip("Never widen the vertical FOV beyond this (portrait phones).")]
        [SerializeField] float maxVerticalFov = 85f;

        Camera cam;
        float designFov;
        float lastAspect = -1f;

        void Awake()
        {
            cam = GetComponent<Camera>();
            designFov = cam.fieldOfView;
        }

        void LateUpdate()
        {
            float aspect = cam.aspect;
            if (Mathf.Abs(aspect - lastAspect) < 0.001f) return;
            lastAspect = aspect;
            cam.fieldOfView = FitFov(designFov, designAspect, aspect, maxVerticalFov);
        }

        /// <summary>vFOV = 2·atan( tan(vFOV₀/2) · A₀ / A ) when A &lt; A₀ (same horizontal view), else vFOV₀.</summary>
        public static float FitFov(float designVerticalFov, float designAspect, float aspect, float maxFov)
        {
            if (aspect >= designAspect) return designVerticalFov;
            float halfTan = Mathf.Tan(designVerticalFov * 0.5f * Mathf.Deg2Rad) * designAspect / aspect;
            return Mathf.Min(maxFov, 2f * Mathf.Atan(halfTan) * Mathf.Rad2Deg);
        }

        void OnDisable()
        {
            if (cam != null) cam.fieldOfView = designFov;
        }
    }
}
