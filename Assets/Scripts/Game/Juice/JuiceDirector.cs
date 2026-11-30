using Lighthouse.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace Lighthouse.Game
{
    /// <summary>
    /// "Juice" (M9, docs/09): small rewards for the eye that make results FEEL good (or bad).
    /// - Floating numbers: "+$150" rises and fades above a saved ship or a cleared one; "−1 hull" in red above a wreck.
    /// - Gold sparkles burst where a ship reaches the harbor.
    /// Like AudioDirector, it only listens to events the game already raises. Reduce motion: numbers fade in place.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class JuiceDirector : MonoBehaviour
    {
        [SerializeField] NightWatchDirector night;
        [SerializeField] ClearanceDirector day;
        [SerializeField] Camera viewCamera;
        [Tooltip("Additive particle material (M_Sparkle).")]
        [SerializeField] Material sparkleMaterial;
        [SerializeField] float popupHeight = 3.4f;

        VisualElement layer;
        ParticleSystem sparkles;

        void OnEnable()
        {
            if (viewCamera == null) viewCamera = Camera.main;
            layer = GetComponent<UIDocument>().rootVisualElement.Q("juice-layer");
            if (sparkles == null) sparkles = BuildSparkles();
            if (night != null)
            {
                night.ShipSaved += OnShipSaved;
                night.ShipWrecked += OnShipWrecked;
            }
            if (day != null) day.Decided += OnDecided;
        }

        void OnDisable()
        {
            if (night != null)
            {
                night.ShipSaved -= OnShipSaved;
                night.ShipWrecked -= OnShipWrecked;
            }
            if (day != null) day.Decided -= OnDecided;
        }

        void OnShipSaved(NightShip ship, int reward)
        {
            Popup(ship.transform.position, $"+${reward}", "popup--money");
            Sparkle(ship.transform.position);
        }

        void OnShipWrecked(NightShip ship) => Popup(ship.transform.position, "-1 hull", "popup--bad");

        void OnDecided(ShipIdentity ship, DecisionResult result)
        {
            if (ship == null || result.MoneyDelta == 0) return;
            string text = result.MoneyDelta > 0 ? $"+${result.MoneyDelta}" : $"-${-result.MoneyDelta}";
            Popup(ship.transform.position, text, result.MoneyDelta > 0 ? "popup--money" : "popup--bad");
        }

        /// <summary>A label placed over a world point, then animated by its USS transition (rise + fade), then removed.</summary>
        public void Popup(Vector3 world, string text, string variant)
        {
            if (layer == null || layer.panel == null || viewCamera == null) return;
            Vector3 point = world + Vector3.up * popupHeight;
            if (viewCamera.WorldToViewportPoint(point).z <= 0f) return;

            Vector2 p = RuntimePanelUtils.CameraTransformWorldToPanel(layer.panel, point, viewCamera);
            Rect origin = layer.worldBound;
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("popup");
            label.AddToClassList(variant);
            label.EnableInClassList("popup--still", GameSettingsService.Current.ReduceMotion);
            label.style.left = p.x - origin.x;
            label.style.top = p.y - origin.y;
            layer.Add(label);
            label.schedule.Execute(() => label.AddToClassList("popup--go")).StartingIn(20);
            label.schedule.Execute(() => label.RemoveFromHierarchy()).StartingIn(1600);
        }

        public void Sparkle(Vector3 at)
        {
            if (sparkles == null) return;
            var emit = new ParticleSystem.EmitParams { position = at + Vector3.up * 0.8f, applyShapeToPosition = true };
            sparkles.Emit(emit, 46);
        }

        /// <summary>One reusable particle system: warm gold sparks that burst outwards, drift up a little, and fade.</summary>
        ParticleSystem BuildSparkles()
        {
            var go = new GameObject("Sparkles");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.45f), new Color(1f, 0.97f, 0.8f));   // lamp.glow → white
            main.gravityModifier = -0.15f;                     // a little lift, like embers
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.8f;
            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = fade;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = sparkleMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }
    }
}
