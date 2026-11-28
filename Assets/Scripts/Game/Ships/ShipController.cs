using System;
using System.Collections;
using Lighthouse.Core;
using UnityEngine;

namespace Lighthouse.Game
{
    /// <summary>
    /// Boat physics on the sea plane. Knows nothing about AI: every think tick it asks its ICaptain for a
    /// ShipCommand (rudder, throttle) and turns that into forces. Formula numbers match the M2 doc, section 6.
    ///
    /// Physics vs visuals: the Rigidbody stays perfectly flat (Y position and X/Z rotation frozen) so
    /// steering is simple and predictable. All bobbing and leaning happens on the "Visual" child (ShipBob).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class ShipController : MonoBehaviour
    {
        [Header("Sail (acceleration, units/s²)")]
        [Tooltip("With Rigidbody Linear Damping c, top speed = thrust / c. 1.5 / 0.5 = 3 u/s.")]
        [SerializeField] float thrust = 1.5f;

        [Header("Rudder (formula 3)")]
        [Tooltip("Yaw rate at full rudder and full authority, degrees/second.")]
        [SerializeField] float maxTurnRate = 35f;
        [Tooltip("Speed at which the rudder reaches full authority. Below it, turning fades out.")]
        [SerializeField] float fullRudderSpeed = 1.5f;

        [Header("Keel (formula 4)")]
        [Tooltip("How fast sideways sliding is killed, 1/s. Boats slide more than cars, so this is lower.")]
        [SerializeField] float keelGrip = 3f;

        [Header("Captain")]
        [Tooltip("Seconds between decisions. 0.1 = 10 Hz: cheap, and calmer-looking than deciding every physics step.")]
        [SerializeField] float thinkInterval = 0.1f;

        [Header("Arrival")]
        [SerializeField] Transform visual;
        [SerializeField] float dockDuration = 2f;

        [Header("Debug")]
        [SerializeField] bool showDebug = true;

        Rigidbody rb;
        float thinkTimer;
        ShipCommand command;

        /// <summary>Whoever steers: test captain (M2), AI captain (M5). Null = drifting.</summary>
        public ICaptain Captain { get; set; }
        public ShipCommand LastCommand => command;
        public bool IsActive { get; private set; } = true;

        /// <summary>Raised once when the ship reaches the harbor (like addEventListener in JS).</summary>
        public event Action<ShipController> Docked;

        public Rigidbody Body => rb;
        public Vector3 Forward
        {
            get { Vector3 f = rb.rotation * Vector3.forward; f.y = 0f; return f.normalized; }
        }
        public Vector3 Right { get { Vector3 f = Forward; return new Vector3(f.z, 0f, -f.x); } } // forward rotated +90° (clockwise)
        public float HeadingDeg => rb.rotation.eulerAngles.y;
        public float ForwardSpeed => Vector3.Dot(rb.linearVelocity, Forward);
        /// <summary>Speed THROUGH the water along the bow (what a ship's log measures). Equals ForwardSpeed without a current.</summary>
        public float WaterSpeed => Vector3.Dot(rb.linearVelocity - WaterCurrent, Forward);
        /// <summary>The sea's current right here (M7). Zero unless the storm is running.</summary>
        static Vector3 WaterCurrent => OceanSurface.Active != null ? OceanSurface.Active.Current : Vector3.zero;
        public float LateralSpeed => Vector3.Dot(rb.linearVelocity, Right);
        /// <summary>Degrees/second, positive = turning to starboard (clockwise seen from above).</summary>
        public float TurnRateDeg => rb.angularVelocity.y * Mathf.Rad2Deg;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            // Enforced in code as well as in the prefab: a ship must never tip over or leave the water.
            rb.useGravity = false;
            rb.constraints = RigidbodyConstraints.FreezePositionY
                           | RigidbodyConstraints.FreezeRotationX
                           | RigidbodyConstraints.FreezeRotationZ;
            // Stagger ships so they don't all think in the same physics step.
            thinkTimer = UnityEngine.Random.value * thinkInterval;
        }

        void FixedUpdate()
        {
            if (!IsActive) return;
            float dt = Time.fixedDeltaTime;

            Vector3 current = WaterCurrent;
            float v = WaterSpeed;   // the rudder and the captain care about speed through the WATER

            thinkTimer -= dt;
            if (thinkTimer <= 0f)
            {
                thinkTimer += thinkInterval;
                Vector3 p = rb.position;
                command = Captain != null
                    ? Captain.Decide(new CaptainContext(Time.fixedTime, thinkInterval, p.x, p.z, HeadingDeg, v))
                    : ShipCommand.Idle;
            }

            // Formula 2: sail thrust along the bow. Water drag = Rigidbody Linear Damping.
            rb.AddForce(Forward * (command.Throttle * thrust * rb.mass));

            // M7 formula 1: drag acts on velocity RELATIVE TO THE WATER: F = −c·(v − u). Unity's damping already
            // applies −c·v, so adding +c·u completes it. A ship with no thrust then drifts at exactly the current's speed.
            if (current.sqrMagnitude > 0f) rb.AddForce(current * (rb.linearDamping * rb.mass));

            // Formula 3: yaw rate from rudder and speed. Unity 3D angular velocity is in RADIANS/s,
            // and +Y is clockwise seen from above = starboard, so rudder +1 → positive ω (no minus sign).
            float omegaDeg = ShipMath.TurnRateDeg(command.Rudder, maxTurnRate, v, fullRudderSpeed);
            rb.angularVelocity = new Vector3(0f, omegaDeg * Mathf.Deg2Rad, 0f);

            // Formula 4: the keel resists sideways motion THROUGH THE WATER (anisotropic drag). In a current
            // the ship may still slide sideways over the ground: that is the drift the captain crabs against.
            Vector3 right = Right;
            float vLat = Vector3.Dot(rb.linearVelocity - current, right);
            rb.linearVelocity -= right * (vLat * (1f - ShipMath.KeepFraction(keelGrip, dt)));
        }

        /// <summary>Per-type handling: big ships turn slowly (docs/04, formula 3). Top speed = thrust / linear damping.</summary>
        public void SetHandling(float turnRateDeg, float thrustAcceleration)
        {
            maxTurnRate = turnRateDeg;
            thrust = thrustAcceleration;
        }

        /// <summary>Called by HarborMouth. Stops steering, raises Docked, then fades the ship out.</summary>
        public void Dock()
        {
            if (!IsActive) return;
            IsActive = false;
            command = ShipCommand.Idle;
            Docked?.Invoke(this);
            StartCoroutine(FadeOutRoutine());
        }

        /// <summary>Stop all control at once (a wreck): no fade, no destroy. The caller animates what happens next.</summary>
        public void Halt()
        {
            IsActive = false;
            command = ShipCommand.Idle;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        /// <summary>The ship sails out of the scene (into the fog): fade out and destroy, without "docking".</summary>
        public void Vanish()
        {
            if (!IsActive) return;
            IsActive = false;
            command = ShipCommand.Idle;
            StartCoroutine(FadeOutRoutine());
        }

        IEnumerator FadeOutRoutine()
        {
            // A coroutine is like an async function that awaits "next frame" each loop.
            Vector3 startScale = visual != null ? visual.localScale : Vector3.one;
            for (float t = 0f; t < dockDuration; t += Time.deltaTime)
            {
                float k = 1f - Mathf.SmoothStep(0f, 1f, t / dockDuration);
                if (visual != null) visual.localScale = startScale * Mathf.Max(k, 0.001f);
                yield return null;
            }
            Destroy(gameObject);
        }

        void Update()
        {
            if (!showDebug || rb == null) return;
            Vector3 p = transform.position + Vector3.up * 0.6f;
            Debug.DrawRay(p, Forward * 3f, Color.cyan);                       // heading
            Debug.DrawRay(p, rb.linearVelocity, new Color(1f, 0.6f, 0.2f));   // actual motion (drift shows as a gap)
        }
    }
}
