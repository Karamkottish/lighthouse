using System;
using System.Collections;
using Lighthouse.Core;
using UnityEngine;

namespace Lighthouse.Game
{
    public enum NightShipState { Sailing, Docked, Wrecked, Lost }

    /// <summary>
    /// A Level 2 ship: hosts the AI captain (CaptainBrain) and its senses, tracks how close it came to rocks,
    /// and plays the wreck sequence when it hits one. Runs before ShipController each physics step
    /// (execution order −50), so the captain decides with fresh perception.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(ShipController))]
    public sealed class NightShip : MonoBehaviour
    {
        const float SenseInterval = 0.1f;   // 10 Hz, same as the captain's think rate

        public CaptainBrain Brain { get; private set; }
        public CaptainSenses Senses { get; private set; }
        public ShipController Ship { get; private set; }
        public ShipType Type { get; private set; }
        public NightShipState State { get; private set; } = NightShipState.Sailing;
        public float MinClearance { get; private set; } = float.MaxValue;
        public float Age { get; private set; }

        public event Action<NightShip> Wrecked;

        ShipTypeInfo info;
        float senseTimer;

        public void Init(ShipType type, int seed, ShipMaterialSet materials, float[] routeX, float[] routeZ)
        {
            Ship = GetComponent<ShipController>();
            Type = type;
            info = ShipTypeInfo.Get(type);
            ShipModelBuilder.Dress(this, type, seed, materials);
            Brain = new CaptainBrain(routeX, routeZ, seed);
            Senses = new CaptainSenses();
            Ship.Captain = Brain;
            senseTimer = UnityEngine.Random.value * SenseInterval;
        }

        void FixedUpdate()
        {
            if (State != NightShipState.Sailing || Brain == null) return;
            NightWatchDirector night = NightWatchDirector.Current;
            if (night == null) return;
            Age += Time.fixedDeltaTime;

            Vector3 p = Ship.Body.position;
            float heading = Ship.HeadingDeg;

            // M7: the captain always feels the current (it's on their instruments, no light needed).
            Vector3 current = OceanSurface.Active != null ? OceanSurface.Active.Current : Vector3.zero;
            Brain.SetCurrent(current.x, current.z);

            // How close did the hull come to a rock? (close-call bonus)
            foreach (Obstacle o in night.Obstacles)
            {
                if (o.Id < 0) continue;   // the island doesn't count for close calls
                MinClearance = Mathf.Min(MinClearance, SensorMath.HullClearance(p.x, p.z, heading, info.HullLength, info.HullBeam, o));
            }

            senseTimer -= Time.fixedDeltaTime;
            if (senseTimer > 0f) return;
            senseTimer += SenseInterval;

            Senses.Scan(Brain, p.x, p.z, heading, night.Obstacles, night.Beam, night.Lightning);
            Brain.See(night.Island);   // the lit lighthouse island is always visible
            for (int r = 0; r < Senses.Rays; r++)
                if (Senses.RaySeen[r] && Senses.RayHitIds[r] >= 0) night.NotifyRockSeen(Senses.RayHitIds[r]);
        }

        void Update()
        {
            if (State != NightShipState.Sailing || Senses == null) return;
            // Debug: the captain's eyes. Green = sees a rock there, grey = hit unseen in the dark, faint = nothing.
            Vector3 p = transform.position + Vector3.up * 0.4f;
            for (int r = 0; r < Senses.Rays; r++)
            {
                float a = (Ship.HeadingDeg - Senses.FanDegrees * 0.5f + Senses.FanDegrees * r / (Senses.Rays - 1)) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                bool hit = Senses.RayLengths[r] < Senses.Range;
                Color c = Senses.RaySeen[r] ? Color.green : hit ? new Color(0.5f, 0.5f, 0.5f) : new Color(1f, 1f, 1f, 0.15f);
                Debug.DrawRay(p, dir * Senses.RayLengths[r], c);
            }
        }

        void OnCollisionEnter(Collision collision)
        {
            if (State != NightShipState.Sailing) return;
            if (collision.collider.GetComponentInParent<WreckHazard>() == null) return;
            Wreck();
        }

        public void MarkDocked() => State = NightShipState.Docked;

        /// <summary>Gave up (frozen too long or the night ended): fade away without a wreck.</summary>
        public void Lose()
        {
            if (State != NightShipState.Sailing) return;
            State = NightShipState.Lost;
            Ship.Vanish();
        }

        void Wreck()
        {
            State = NightShipState.Wrecked;
            Ship.Halt();
            Transform visual = transform.Find("Visual");
            var bob = visual != null ? visual.GetComponent<ShipBob>() : null;
            if (bob != null) bob.enabled = false;          // stop riding the waves: we're sinking now
            var sway = Camera.main != null ? Camera.main.GetComponent<CameraSway>() : null;
            if (sway != null) sway.AddTrauma(0.6f);
            Wrecked?.Invoke(this);
            StartCoroutine(SinkRoutine(visual));
        }

        IEnumerator SinkRoutine(Transform visual)
        {
            NightWatchDirector.Current?.SpawnDebris(transform.position);
            Vector3 startPos = visual != null ? visual.localPosition : Vector3.zero;
            Quaternion startRot = visual != null ? visual.localRotation : Quaternion.identity;
            var endRot = Quaternion.Euler(12f, 0f, UnityEngine.Random.value < 0.5f ? 35f : -35f);
            const float seconds = 5f;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                if (visual != null)
                {
                    visual.localRotation = Quaternion.Slerp(startRot, endRot, Mathf.Min(1f, k * 2f));  // heel over first…
                    visual.localPosition = startPos + Vector3.down * (k * k * 2.2f);                   // …then slip under
                }
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
