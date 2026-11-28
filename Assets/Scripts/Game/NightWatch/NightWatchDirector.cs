using System;
using System.Collections.Generic;
using Lighthouse.Core;
using UnityEngine;

namespace Lighthouse.Game
{
    /// <summary>
    /// Level 2, "Night Watch": runs one night. Builds the seeded rock field, spawns ships with AI captains,
    /// exposes what captains can perceive (rocks, island, the beam's lit sector), scores docked ships, counts wrecks
    /// against 3 hull tokens, and advances (or retries) the night. Money is the same purse as Level 1, and the
    /// Upgrade Shop works here too (IUpgradeShopBackend).
    /// </summary>
    public sealed class NightWatchDirector : MonoBehaviour, IUpgradeShopBackend
    {
        const string MoneyKey = "lh.money";
        const string NightKey = "lh.level2.night";
        const string SeedKey = "lh.level2.seed";
        public const string BestNightKey = "lh.level2.bestNight";     // M8: highest night survived
        public const string BestEarnedKey = "lh.level2.bestEarned";   // M8: most money earned in one night

        [SerializeField] ShipController shipPrefab;
        [SerializeField] HarborMouth harbor;
        [SerializeField] ShipMaterialSet shipMaterials;
        [SerializeField] LighthouseBeam beam;
        [SerializeField] RockField rockField;
        [SerializeField] BaseUpgradeVisuals baseVisuals;
        [Tooltip("Particle material for wreck debris and splashes.")]
        [SerializeField] Material debrisMaterial;
        [SerializeField] float spawnRadius = 48f;
        [SerializeField] float arcHalfAngle = 50f;
        [Tooltip("A ship that is still at sea after this many seconds gives up and leaves (no penalty).")]
        [SerializeField] float giveUpSeconds = 240f;

        public static NightWatchDirector Current { get; private set; }

        readonly List<NightShip> ships = new List<NightShip>();
        readonly List<Obstacle> obstacles = new List<Obstacle>();
        float spawnTimer;
        float endTimer = -1f;
        float baseLightBudget = -1f;
        int money;
        int baseSeed;

        public NightSettings Settings { get; private set; }
        public NightScore Score { get; private set; }
        public int Night { get; private set; } = 1;
        public int HullTokens { get; private set; }
        public int Spawned { get; private set; }
        public int Resolved { get; private set; }
        public bool NightRunning { get; private set; }
        public bool LastNightWon { get; private set; }
        public int LastPerfectBonus { get; private set; }
        public IReadOnlyList<NightShip> Ships => ships;
        public IReadOnlyList<Obstacle> Obstacles => obstacles;
        public Obstacle Island { get; } = new Obstacle(-1, 0f, 0f, 5.2f);
        public BeamSector Beam { get; private set; } = BeamSector.Dark;
        /// <summary>True while lightning lets every captain see every rock (set by StormDirector, M7).</summary>
        public bool Lightning { get; set; }
        /// <summary>Tonight's weather (M7): rain, current, lightning, waves. Chosen with the rocks, from the same seed.</summary>
        public StormSettings Storm { get; private set; }

        // IUpgradeShopBackend
        public int Money => money;
        public UpgradeState Upgrades { get; private set; }
        public event Action<UpgradeId, int> UpgradeBought;

        public event Action NightStarted;
        public event Action<bool> NightEnded;                 // true = survived the night
        public event Action<NightShip, int> ShipSaved;         // reward
        public event Action<NightShip> ShipWrecked;
        /// <summary>A captain noticed a rock in the light (the tutorial listens).</summary>
        public event Action<int> RockNoticed;

        /// <summary>Tutorial: no ships spawn while true (learn to aim and focus first).</summary>
        public bool HoldSpawns { get; set; }
        /// <summary>Tutorial: ships spawned while true panic half as fast in the dark.</summary>
        public bool Gentle { get; set; }

        void Awake()
        {
            Current = this;
            Upgrades = new UpgradeState(new PlayerPrefsStore());
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            PlayerPrefs.SetInt(MoneyKey, money);
            PlayerPrefs.Save();
        }

        void Start()
        {
            money = PlayerPrefs.GetInt(MoneyKey, 0);
            if (!PlayerPrefs.HasKey(SeedKey)) PlayerPrefs.SetInt(SeedKey, Environment.TickCount & 0x7FFFFFFF);
            baseSeed = PlayerPrefs.GetInt(SeedKey);
            ApplyUpgrades(false);
            StartNight(Mathf.Max(1, PlayerPrefs.GetInt(NightKey, 1)));
        }

        public void StartNight(int night)
        {
            foreach (NightShip s in ships) if (s != null) Destroy(s.gameObject);
            ships.Clear();

            Night = night;
            Settings = NightPlan.For(night, baseSeed);      // same seed for the same night → a failed night retries the same rocks
            Storm = StormPlan.For(night, Settings.Seed);    // …and the same weather
            Lightning = false;
            List<RockSpec> rocks = RockFieldGenerator.Generate(Settings.Seed, Settings.RockCount);
            obstacles.Clear();
            for (int i = 0; i < rocks.Count; i++) obstacles.Add(rocks[i].ToObstacle(i));
            obstacles.Add(Island);
            if (rockField != null) rockField.Build(rocks, shipMaterials);

            RenderSettings.fogDensity = Settings.FogDensity;
            HullTokens = Settings.HullTokens;
            Score = new NightScore();
            Spawned = 0;
            Resolved = 0;
            spawnTimer = 3f;
            endTimer = -1f;
            NightRunning = true;
            PlayerPrefs.SetInt(NightKey, Night);
            PlayerPrefs.Save();
            NightStarted?.Invoke();
        }

        /// <summary>Summary button: the next night if you survived, otherwise the same night again.</summary>
        public void ContinueAfterNight() => StartNight(Night);

        void Update()
        {
            Beam = beam != null && beam.isActiveAndEnabled
                ? new BeamSector(beam.Origin.x, beam.Origin.z, beam.Yaw, beam.Spread, beam.Reach)
                : BeamSector.Dark;
            if (!NightRunning) return;

            for (int i = ships.Count - 1; i >= 0; i--)
            {
                NightShip s = ships[i];
                if (s == null) { ships.RemoveAt(i); continue; }
                if (s.State == NightShipState.Sailing && s.Age > giveUpSeconds)
                {
                    s.Lose();
                    Resolved++;
                }
            }

            if (!HoldSpawns) spawnTimer -= Time.deltaTime;
            if (!HoldSpawns && Spawned < Settings.ShipCount && CountSailing() < Settings.MaxAtOnce && spawnTimer <= 0f)
            {
                spawnTimer = Settings.SpawnInterval;
                Spawn();
            }

            bool lostAllHulls = HullTokens <= 0;
            if (Resolved >= Settings.ShipCount || lostAllHulls)
            {
                if (endTimer < 0f) endTimer = lostAllHulls ? 3.5f : 2.5f;
                endTimer -= Time.deltaTime;
                if (endTimer <= 0f) EndNight(!lostAllHulls);
            }
        }

        int CountSailing()
        {
            int n = 0;
            foreach (NightShip s in ships) if (s != null && s.State == NightShipState.Sailing) n++;
            return n;
        }

        void Spawn()
        {
            int seed = Settings.Seed + 7919 * (Spawned + 1);
            var rng = new System.Random(seed);
            float bearing = (float)(rng.NextDouble() * 2.0 - 1.0) * arcHalfAngle;
            ShipMath.PointOnBearing(0f, 0f, spawnRadius, bearing, out float x, out float z);

            Vector3[] route = harbor.Route;
            var rx = new float[route.Length];
            var rz = new float[route.Length];
            for (int i = 0; i < route.Length; i++) { rx[i] = route[i].x; rz[i] = route[i].z; }
            float heading = BeamMath.BearingDeg(rx[0] - x, rz[0] - z);

            ShipController ship = Instantiate(shipPrefab, new Vector3(x, 0f, z), Quaternion.Euler(0f, heading, 0f));
            var night = ship.gameObject.AddComponent<NightShip>();
            var type = (ShipType)rng.Next(ShipTypeInfo.Count);
            night.Init(type, seed, shipMaterials, rx, rz);
            if (Gentle) night.Brain.Panic.RiseInDark *= 0.5f;
            ship.name = $"{ShipTypeInfo.Get(type).DisplayName} {Spawned + 1}";
            night.Wrecked += OnWrecked;
            ship.Docked += OnDocked;
            ships.Add(night);
            Spawned++;
        }

        void OnDocked(ShipController ship)
        {
            ship.Docked -= OnDocked;
            var night = ship.GetComponent<NightShip>();
            if (night == null || night.State != NightShipState.Sailing) return;
            night.MarkDocked();
            int reward = Score.Dock(night.Brain.Panic.Average, night.MinClearance);
            money += reward;
            Resolved++;
            Save();
            ShipSaved?.Invoke(night, reward);
        }

        void OnWrecked(NightShip night)
        {
            night.Wrecked -= OnWrecked;
            Score.Wreck();
            HullTokens--;
            Resolved++;
            ShipWrecked?.Invoke(night);
        }

        void EndNight(bool won)
        {
            NightRunning = false;
            foreach (NightShip s in ships) if (s != null) s.Lose();   // anyone still out there turns back
            LastNightWon = won;
            LastPerfectBonus = Score.PerfectBonus(won);
            money += LastPerfectBonus;
            if (won)
            {
                // M8: personal bests, shown on the title screen.
                if (Night > PlayerPrefs.GetInt(BestNightKey, 0)) PlayerPrefs.SetInt(BestNightKey, Night);
                int tonight = Score.Earned + LastPerfectBonus;
                if (tonight > PlayerPrefs.GetInt(BestEarnedKey, 0)) PlayerPrefs.SetInt(BestEarnedKey, tonight);
            }
            if (won) Night++;
            PlayerPrefs.SetInt(NightKey, Night);
            Save();
            NightEnded?.Invoke(won);
        }

        public void NotifyRockSeen(int id)
        {
            if (rockField != null) rockField.Glint(id);
            RockNoticed?.Invoke(id);
        }

        /// <summary>Wreck effect: dark debris and white spray (a small burst particle system, destroyed after).</summary>
        public void SpawnDebris(Vector3 at)
        {
            var go = new GameObject("Wreck debris");
            go.transform.position = at + Vector3.up * 0.3f;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 1f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.18f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 0.92f, 0.97f), new Color(0.23f, 0.17f, 0.12f));
            main.gravityModifier = 0.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 40) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.6f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            if (debrisMaterial != null) renderer.sharedMaterial = debrisMaterial;
            ps.Play();
            Destroy(go, 4f);
        }

        // ---- upgrades (shared with Level 1) ---------------------------------------------------------

        public bool BuyUpgrade(UpgradeId id)
        {
            int cost = Upgrades.NextCost(id);
            if (cost <= 0 || money < cost) return false;
            money -= cost;
            Upgrades.TryBuy(id, cost);
            Save();
            ApplyUpgrades(true);
            UpgradeBought?.Invoke(id, Upgrades.Level(id));
            return true;
        }

        void ApplyUpgrades(bool animate)
        {
            if (beam != null)
            {
                if (baseLightBudget < 0f) baseLightBudget = beam.LightBudget;
                beam.LightBudget = baseLightBudget * Upgrades.LightBudgetMultiplier;   // the Fresnel lens matters here
            }
            if (baseVisuals != null) baseVisuals.Apply(Upgrades, animate);
        }

        void Save()
        {
            PlayerPrefs.SetInt(MoneyKey, money);
            PlayerPrefs.Save();
        }

        [ContextMenu("Reset Level 2 progress (night + rock seed)")]
        public void ResetNights()
        {
            PlayerPrefs.DeleteKey(NightKey);
            PlayerPrefs.DeleteKey(SeedKey);
            PlayerPrefs.Save();
            Debug.Log("[Lighthouse] Level 2 progress reset. Restart Play mode.");
        }
    }
}
