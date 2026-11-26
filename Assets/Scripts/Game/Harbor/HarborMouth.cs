using System;
using UnityEngine;

namespace Lighthouse.Game
{
    /// <summary>
    /// The harbor entrance: a trigger volume between the two piers, plus the route ships follow to reach it.
    /// A trigger is a collider that reports overlaps (OnTriggerEnter) instead of blocking, like a
    /// "mouseenter" event for physics. At least one side needs a Rigidbody: the ships have one.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class HarborMouth : MonoBehaviour
    {
        [Tooltip("Waypoints in order: Offing (west of the island) → Approach (outside the mouth) → Berth (inside).")]
        [SerializeField] Transform[] route;

        Vector3[] routeCache;

        public int DockedCount { get; private set; }
        public event Action<ShipController> ShipDocked;

        /// <summary>World positions of the route, on the sea plane.</summary>
        public Vector3[] Route
        {
            get
            {
                if (routeCache == null || routeCache.Length != route.Length) routeCache = new Vector3[route.Length];
                for (int i = 0; i < route.Length; i++)
                {
                    Vector3 p = route[i].position;
                    routeCache[i] = new Vector3(p.x, 0f, p.z);
                }
                return routeCache;
            }
        }

        void Reset() => GetComponent<BoxCollider>().isTrigger = true;  // runs when the component is first added
        void Awake() => GetComponent<BoxCollider>().isTrigger = true;

        void OnTriggerEnter(Collider other)
        {
            // The collider belongs to the ship root; GetComponentInParent also works if it sits on a child.
            ShipController ship = other.GetComponentInParent<ShipController>();
            if (ship == null || !ship.IsActive) return;
            DockedCount++;
            ship.Dock();
            ShipDocked?.Invoke(ship);
        }

        void OnDrawGizmos()
        {
            // Scene-view helper: the route as a dotted path.
            if (route == null) return;
            Gizmos.color = new Color(0.24f, 1f, 0.6f, 0.9f);
            for (int i = 0; i < route.Length; i++)
            {
                if (route[i] == null) continue;
                Gizmos.DrawWireSphere(route[i].position, 0.6f);
                if (i > 0 && route[i - 1] != null) Gizmos.DrawLine(route[i - 1].position, route[i].position);
            }
        }
    }
}
