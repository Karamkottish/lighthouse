using System.Collections.Generic;
using Lighthouse.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Lighthouse.Game
{
    /// <summary>
    /// M2 test spawner: launches ships from the foggy north arc and gives each a WaypointCaptain that
    /// follows the harbor route. Press N to launch one now. M6 replaces this with the night schedule.
    /// </summary>
    public sealed class ShipSpawner : MonoBehaviour
    {
        [SerializeField] ShipController shipPrefab;
        [SerializeField] HarborMouth harbor;
        [Header("Where ships appear (formula 1)")]
        [Tooltip("Distance from this object (put it on the lighthouse at the origin).")]
        [SerializeField] float spawnRadius = 45f;
        [Tooltip("Ships appear between bearing −X and +X degrees (0 = due north).")]
        [SerializeField] float arcHalfAngle = 50f;
        [Header("When")]
        [Tooltip("Seconds between automatic launches. 0 = only when pressing N.")]
        [SerializeField] float autoInterval = 14f;
        [SerializeField] float firstShipDelay = 2f;
        [SerializeField] int maxShips = 3;
        [SerializeField] bool showDebug = true;

        readonly List<ShipController> ships = new List<ShipController>();
        float timer;
        int launched;
        int docked;

        public IReadOnlyList<ShipController> Ships => ships;

        void Start() => timer = firstShipDelay;

        void Update()
        {
            // Destroyed ships compare equal to null in Unity; clean them out (backwards so indices stay valid).
            for (int i = ships.Count - 1; i >= 0; i--)
                if (ships[i] == null) ships.RemoveAt(i);

            if (Keyboard.current != null && Keyboard.current.nKey.wasPressedThisFrame) TrySpawn();

            if (autoInterval > 0f)
            {
                timer -= Time.deltaTime;
                if (timer <= 0f)
                {
                    timer = autoInterval;
                    TrySpawn();
                }
            }
        }

        public ShipController TrySpawn()
        {
            if (shipPrefab == null || harbor == null) return null;
            if (CountActive() >= maxShips) return null;

            Vector3 center = transform.position;
            float bearing = Random.Range(-arcHalfAngle, arcHalfAngle);
            ShipMath.PointOnBearing(center.x, center.z, spawnRadius, bearing, out float x, out float z);

            Vector3[] route = harbor.Route;
            Vector3 first = route[0];
            float heading = BeamMath.BearingDeg(first.x - x, first.z - z); // start already facing the first waypoint

            ShipController ship = Instantiate(shipPrefab, new Vector3(x, 0f, z), Quaternion.Euler(0f, heading, 0f));
            ship.name = $"Ship {++launched}";

            var xs = new float[route.Length];
            var zs = new float[route.Length];
            for (int i = 0; i < route.Length; i++)
            {
                xs[i] = route[i].x;
                zs[i] = route[i].z;
            }
            ship.Captain = new WaypointCaptain(xs, zs);
            ship.Docked += OnShipDocked;
            ships.Add(ship);
            return ship;
        }

        int CountActive()
        {
            int n = 0;
            foreach (ShipController s in ships)
                if (s != null && s.IsActive) n++;
            return n;
        }

        void OnShipDocked(ShipController ship)
        {
            docked++;
            ship.Docked -= OnShipDocked; // always unsubscribe, like removeEventListener
        }

        void OnGUI()
        {
            if (!showDebug) return;
            GUI.Label(new Rect(10, 10, 600, 24),
                $"Ships at sea: {CountActive()}/{maxShips}    Docked: {docked}    [N] launch a ship");
        }
    }
}
