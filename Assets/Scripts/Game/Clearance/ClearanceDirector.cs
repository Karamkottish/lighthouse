using System;
using System.Collections.Generic;
using Lighthouse.Core;
using UnityEngine;

namespace Lighthouse.Game
{
    /// <summary>PlayerPrefs as an IKeyValueStore, so the pure-C# UpgradeState can save without knowing Unity.</summary>
    public sealed class PlayerPrefsStore : IKeyValueStore
    {
        public int GetInt(string key, int defaultValue) => PlayerPrefs.GetInt(key, defaultValue);
        public void SetInt(string key, int value) => PlayerPrefs.SetInt(key, value);
        public void Save() => PlayerPrefs.Save();
    }

    /// <summary>
    /// Level 1, "Harbor Clearance": runs a shift. Spawns ships with generated papers, sends each to a free
    /// inspection buoy, waits for the keeper's decision, scores it with ClearanceLedger, then routes the ship:
    /// approved DOCK → into the harbor, approved TRANSIT → north then out west, denied → back into the fog.
    /// Also owns the upgrades (UpgradeState) and applies their effects. Money and upgrades persist in PlayerPrefs.
    /// </summary>
    public sealed class ClearanceDirector : MonoBehaviour, IUpgradeShopBackend
    {
        const string MoneyKey = "lh.money";
        const string ShiftKey = "lh.level1.shift";

        [SerializeField] ShipController shipPrefab;
        [SerializeField] HarborMouth harbor;
        [SerializeField] ShipMaterialSet shipMaterials;
        [Tooltip("All 5 inspection buoys, ordered WEST → EAST. Index 0 and 4 are unlocked by the 'Extra inspection buoy' upgrade.")]
        [SerializeField] Transform[] anchorages;
        [SerializeField] LighthouseBeam beam;
        [SerializeField] BaseUpgradeVisuals baseVisuals;
        [Header("Traffic")]
        [SerializeField] float spawnRadius = 48f;
        [SerializeField] float arcHalfAngle = 52f;
        [Tooltip("Transit ships first head north to this z (clear of the buoys), then west.")]
        [SerializeField] float transitLaneZ = 38f;
        [SerializeField] float transitExitX = -80f;
        [Tooltip("Denied ships turn back north to this z and vanish in the fog.")]
        [SerializeField] float departZ = 58f;
        [Tooltip("Docking ships waiting east of this x first sail south to the south lane (below the buoys).")]
        [SerializeField] float southLaneFromX = 8f;
        [SerializeField] float southLaneZ = 10f;
        [Tooltip("0 = a different set of ships every play; any other value = repeatable.")]
        [SerializeField] int seed = 0;

        readonly List<ShipIdentity> ships = new List<ShipIdentity>();
        ShipIdentity[] anchorageOwners;
        ShipGenerator generator;
        System.Random rng;
        float spawnTimer;
        float endTimer = -1f;
        float baseLightBudget = -1f;

        public ShiftSettings Settings { get; private set; }
        public Regulations Rules => Settings.Regulations;
        public ClearanceLedger Ledger { get; private set; }
        public UpgradeState Upgrades { get; private set; }
        public int Money => Ledger != null ? Ledger.Money : PlayerPrefs.GetInt(MoneyKey, 0);
        public int Shift { get; private set; } = 1;
        public int Spawned { get; private set; }
        public int Processed { get; private set; }
        public int ShiftStartMoney { get; private set; }
        public bool ShiftRunning { get; private set; }
        public float Patience => Settings.PatienceSeconds * Upgrades.PatienceMultiplier;
        public IReadOnlyList<ShipIdentity> Ships => ships;
        /// <summary>Tutorial: while true, waiting captains don't lose patience (take your time reading).</summary>
        public bool PatiencePaused { get; set; }

        public event Action ShiftStarted;
        public event Action ShiftEnded;
        public event Action<ShipIdentity> ShipArrived;      // reached its buoy: can be inspected
        public event Action<ShipIdentity, DecisionResult> Decided;
        public event Action<UpgradeId, int> UpgradeBought;

        void Awake()
        {
            Upgrades = new UpgradeState(new PlayerPrefsStore());
            anchorageOwners = new ShipIdentity[anchorages.Length];
        }

        void Start()
        {
            int baseSeed = seed != 0 ? seed : Environment.TickCount;
            rng = new System.Random(baseSeed);
            Shift = Mathf.Clamp(PlayerPrefs.GetInt(ShiftKey, 1), 1, ShiftPlan.Level1Shifts);
            StartShift(Shift, PlayerPrefs.GetInt(MoneyKey, 0));
            ApplyUpgrades(animate: false);
        }

        public void StartShift(int shift, int money)
        {
            Shift = Mathf.Clamp(shift, 1, ShiftPlan.Level1Shifts);
            Settings = ShiftPlan.Level1(Shift, rng.Next());
            generator = new ShipGenerator(rng.Next());
            Ledger = new ClearanceLedger(money);
            ApplyLedgerUpgrades();
            ShiftStartMoney = money;
            Spawned = 0;
            Processed = 0;
            spawnTimer = 2f;
            endTimer = -1f;
            ShiftRunning = true;
            PlayerPrefs.SetInt(ShiftKey, Shift);
            PlayerPrefs.Save();
            ShiftStarted?.Invoke();
        }

        /// <summary>Called by the summary screen's button.</summary>
        public void ContinueAfterShift()
        {
            int next = Shift >= ShiftPlan.Level1Shifts ? 1 : Shift + 1;   // replaying Level 1 keeps your money
            StartShift(next, Ledger.Money);
        }

        // ------------------------------------------------------------------ upgrades

        /// <summary>Buy the next level of an upgrade. Returns true if bought.</summary>
        public bool BuyUpgrade(UpgradeId id)
        {
            int cost = Upgrades.NextCost(id);
            if (cost <= 0 || !Ledger.Spend(cost)) return false;
            Upgrades.TryBuy(id, cost);                 // money already taken from the ledger
            ShiftStartMoney -= cost;                   // so "earned this shift" ignores shopping
            SaveMoney();
            ApplyUpgrades(animate: true);
            UpgradeBought?.Invoke(id, Upgrades.Level(id));
            return true;
        }

        void ApplyLedgerUpgrades()
        {
            Ledger.DockFeeMultiplier = Upgrades.DockFeeMultiplier;
            Ledger.ApprovalFine = Upgrades.WrongApprovalFine;
        }

        void ApplyUpgrades(bool animate)
        {
            if (Ledger != null) ApplyLedgerUpgrades();
            for (int i = 0; i < anchorages.Length; i++)
                if (anchorages[i] != null) anchorages[i].gameObject.SetActive(IsAnchorageActive(i));
            if (beam != null)
            {
                if (baseLightBudget < 0f) baseLightBudget = beam.LightBudget;
                beam.LightBudget = baseLightBudget * Upgrades.LightBudgetMultiplier;
            }
            if (baseVisuals != null) baseVisuals.Apply(Upgrades, animate);
        }

        /// <summary>3 buoys = the middle three; 4 adds the west one; 5 adds the east one.</summary>
        bool IsAnchorageActive(int index)
        {
            int count = Mathf.Clamp(Upgrades.AnchorageCount, 3, anchorages.Length);
            int first = count >= 4 ? 0 : 1;
            int last = count >= 5 ? anchorages.Length - 1 : anchorages.Length - 2;
            return index >= first && index <= last;
        }

        [ContextMenu("Reset Level 1 progress (money, shift, upgrades)")]
        public void ResetProgress()
        {
            PlayerPrefs.DeleteKey(MoneyKey);
            PlayerPrefs.DeleteKey(ShiftKey);
            (Upgrades ?? new UpgradeState(new PlayerPrefsStore())).ResetAll();
            PlayerPrefs.Save();
            Debug.Log("[Lighthouse] Progress reset. Restart Play mode.");
        }

        [ContextMenu("Cheat: add $1000 (testing the shop)")]
        public void CheatMoney()
        {
            if (Ledger == null) return;
            Ledger.AddBonus(1000);
            SaveMoney();
        }

        // ------------------------------------------------------------------ per frame

        void Update()
        {
            float dt = Time.deltaTime;
            UpdateSpawning(dt);
            UpdateShips(dt);

            if (ShiftRunning && Processed >= Settings.ShipCount)
            {
                if (endTimer < 0f) endTimer = 2.5f;
                endTimer -= dt;
                if (endTimer <= 0f)
                {
                    ShiftRunning = false;
                    SaveMoney();
                    ShiftEnded?.Invoke();
                }
            }
        }

        void UpdateSpawning(float dt)
        {
            if (!ShiftRunning || Spawned >= Settings.ShipCount || shipPrefab == null) return;
            spawnTimer -= dt;
            if (spawnTimer > 0f) return;

            int slot = -1;
            for (int i = 0; i < anchorages.Length && slot < 0; i++)
                if (IsAnchorageActive(i) && anchorageOwners[i] == null) slot = i;
            if (slot < 0) return;                      // all active buoys busy: try again next frame
            spawnTimer = Settings.SpawnInterval;
            Spawn(slot);
        }

        void Spawn(int slot)
        {
            Vector3 buoy = anchorages[slot].position;
            // Each buoy gets its own slice of the northern arc (west buoy ← west slice), so an arriving ship
            // never has to cut across ships already waiting at the other buoys (docs/03, formula 5).
            float slice = 2f * arcHalfAngle / anchorages.Length;
            float bearing = -arcHalfAngle + slice * (slot + 0.15f + 0.7f * (float)rng.NextDouble());
            ShipMath.PointOnBearing(0f, 0f, spawnRadius, bearing, out float x, out float z);
            float heading = BeamMath.BearingDeg(buoy.x - x, buoy.z - z);

            ShipController ship = Instantiate(shipPrefab, new Vector3(x, 0f, z), Quaternion.Euler(0f, heading, 0f));
            var identity = ship.gameObject.AddComponent<ShipIdentity>();
            bool violator = rng.NextDouble() < Settings.ViolationChance;
            identity.Init(generator.Generate(Rules, violator), shipMaterials);
            identity.Anchorage = slot;
            anchorageOwners[slot] = identity;
            ship.Captain = new WaypointCaptain(new[] { buoy.x }, new[] { buoy.z }, stopAtEnd: true);
            ships.Add(identity);
            Spawned++;
        }

        void UpdateShips(float dt)
        {
            for (int i = ships.Count - 1; i >= 0; i--)
            {
                ShipIdentity s = ships[i];
                if (s == null)
                {
                    ships.RemoveAt(i);
                    continue;
                }

                switch (s.State)
                {
                    case ClearanceState.Approaching:
                    {
                        Vector3 buoy = anchorages[s.Anchorage].position;
                        Vector3 p = s.transform.position;
                        float d = new Vector2(p.x - buoy.x, p.z - buoy.z).magnitude;
                        if (d < 3.5f && s.Ship.ForwardSpeed < 0.8f)
                        {
                            s.State = ClearanceState.Waiting;
                            s.WaitTime = 0f;
                            ShipArrived?.Invoke(s);
                        }
                        break;
                    }
                    case ClearanceState.Waiting:
                        if (!PatiencePaused) s.WaitTime += dt;
                        if (s.WaitTime >= Patience)
                        {
                            DecisionResult r = Ledger.Timeout(s.Profile, Rules);
                            Depart(s, approved: false);
                            SaveMoney();
                            Decided?.Invoke(s, r);
                        }
                        break;
                    case ClearanceState.Departing:
                    {
                        if (!s.Ship.IsActive) break;   // docking or vanishing already
                        Vector3 p = s.transform.position;
                        if (new Vector2(p.x - s.DepartureEnd.x, p.z - s.DepartureEnd.z).magnitude < 4f)
                            s.Ship.Vanish();
                        break;
                    }
                }
            }
        }

        /// <summary>The keeper's decision on a waiting ship. Returns the scored result (also raised as Decided).</summary>
        public DecisionResult? Decide(ShipIdentity s, bool approve)
        {
            if (s == null || s.State != ClearanceState.Waiting) return null;
            DecisionResult result = Ledger.Decide(s.Profile, Rules, approve);
            Depart(s, approve);
            SaveMoney();
            Decided?.Invoke(s, result);
            return result;
        }

        void Depart(ShipIdentity s, bool approved)
        {
            Processed++;
            if (s.Anchorage >= 0 && anchorageOwners[s.Anchorage] == s) anchorageOwners[s.Anchorage] = null;
            s.State = ClearanceState.Departing;

            Vector3 p = s.transform.position;
            Vector3[] route;
            if (approved && s.Profile.Request == ClearanceRequest.Dock && harbor != null)
            {
                // offing → approach → berth. Ships waiting east of the island first sail south to the
                // "south lane", below the buoy line, so their long hulls never sweep through waiting ships.
                Vector3[] harborRoute = harbor.Route;
                if (p.x > southLaneFromX)
                {
                    route = new Vector3[harborRoute.Length + 1];
                    route[0] = new Vector3(p.x, 0f, southLaneZ);
                    Array.Copy(harborRoute, 0, route, 1, harborRoute.Length);
                }
                else route = harborRoute;
            }
            else if (approved)
                route = new[] { new Vector3(p.x, 0f, transitLaneZ), new Vector3(transitExitX, 0f, transitLaneZ) };
            else
                route = new[] { new Vector3(p.x, 0f, departZ) };                   // turned away: back into the fog
            s.DepartureEnd = route[route.Length - 1];

            var xs = new float[route.Length];
            var zs = new float[route.Length];
            for (int i = 0; i < route.Length; i++) { xs[i] = route[i].x; zs[i] = route[i].z; }
            s.Ship.Captain = new WaypointCaptain(xs, zs);
        }

        void SaveMoney()
        {
            PlayerPrefs.SetInt(MoneyKey, Ledger.Money);
            PlayerPrefs.Save();
        }

        void OnDestroy()
        {
            if (Ledger != null) SaveMoney();
        }
    }
}
