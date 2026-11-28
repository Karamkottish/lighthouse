using System;
using System.Collections.Generic;

namespace Lighthouse.Core
{
    public enum UpgradeId { InspectionBuoy, ContainerCranes, CaptainsLounge, RecordsTerminal, CoastGuardCutter, FresnelLens }

    public sealed class UpgradeDefinition
    {
        public UpgradeId Id { get; }
        public string Name { get; }
        public string Category { get; }          // HARBOR, OFFICE, LIGHTHOUSE
        public string Description { get; }
        public string[] LevelEffects { get; }     // what each level gives, shown as "Next: …"
        public int[] Costs { get; }
        public int MaxLevel => Costs.Length;

        public UpgradeDefinition(UpgradeId id, string name, string category, string description, int[] costs, string[] levelEffects)
        {
            Id = id; Name = name; Category = category; Description = description; Costs = costs; LevelEffects = levelEffects;
        }
    }

    /// <summary>Everything the shop sells. Costs are balanced in docs/04 (formula 4: payback time).</summary>
    public static class UpgradeCatalog
    {
        public static readonly UpgradeDefinition[] All =
        {
            new UpgradeDefinition(UpgradeId.InspectionBuoy, "Extra inspection buoy", "HARBOR",
                "More ships can wait for clearance at once, so fewer captains give up.",
                new[] { 300, 600 }, new[] { "4 buoys", "5 buoys" }),
            new UpgradeDefinition(UpgradeId.ContainerCranes, "Container cranes", "HARBOR",
                "Faster unloading means you can charge more. A crane is built on the pier for each level.",
                new[] { 250, 500, 900 }, new[] { "+15% dock fees", "+30% dock fees", "+45% dock fees" }),
            new UpgradeDefinition(UpgradeId.CaptainsLounge, "Captains' lounge", "HARBOR",
                "Coffee and a warm room on the quay: captains wait longer before giving up.",
                new[] { 200, 450 }, new[] { "+25% patience", "+50% patience" }),
            new UpgradeDefinition(UpgradeId.RecordsTerminal, "Port records terminal", "OFFICE",
                "Looks up each captain's license and shows how many days it is still valid (or how long ago it expired).",
                new[] { 400 }, new[] { "License day counter in the dossier" }),
            new UpgradeDefinition(UpgradeId.CoastGuardCutter, "Coast guard cutter", "HARBOR",
                "A patrol boat moored in the harbor intercepts violators you let in by mistake.",
                new[] { 700 }, new[] { "Wrong-approval fine $200 → $100" }),
            new UpgradeDefinition(UpgradeId.FresnelLens, "Fresnel lens", "LIGHTHOUSE",
                "A finer lens for the lamp: a brighter lantern now, and a longer beam for Level 2 (Night Watch).",
                new[] { 350, 700 }, new[] { "+20% light budget", "+40% light budget" }),
        };

        public static UpgradeDefinition Get(UpgradeId id) => All[(int)id];
    }

    /// <summary>Where upgrade levels are saved. PlayerPrefs in the game, a dictionary in tests.</summary>
    public interface IKeyValueStore
    {
        int GetInt(string key, int defaultValue);
        void SetInt(string key, int value);
        void Save();
    }

    public sealed class MemoryStore : IKeyValueStore
    {
        readonly Dictionary<string, int> values = new Dictionary<string, int>();
        public int GetInt(string key, int defaultValue) => values.TryGetValue(key, out int v) ? v : defaultValue;
        public void SetInt(string key, int value) => values[key] = value;
        public void Save() { }
    }

    /// <summary>
    /// Owned upgrade levels plus their effects on the game. The shop asks "can I buy?", the director asks
    /// "how many buoys, what fee multiplier?". Money itself lives in the ClearanceLedger.
    /// </summary>
    public sealed class UpgradeState
    {
        readonly IKeyValueStore store;
        readonly int[] levels = new int[UpgradeCatalog.All.Length];

        public event Action<UpgradeId, int> Purchased;

        public UpgradeState(IKeyValueStore store)
        {
            this.store = store;
            foreach (UpgradeDefinition d in UpgradeCatalog.All)
                levels[(int)d.Id] = Math.Clamp(store.GetInt(Key(d.Id), 0), 0, d.MaxLevel);
        }

        public int Level(UpgradeId id) => levels[(int)id];
        public bool IsMaxed(UpgradeId id) => Level(id) >= UpgradeCatalog.Get(id).MaxLevel;

        /// <summary>Price of the next level, or −1 if already at max.</summary>
        public int NextCost(UpgradeId id) => IsMaxed(id) ? -1 : UpgradeCatalog.Get(id).Costs[Level(id)];

        public bool CanBuy(UpgradeId id, int money) => !IsMaxed(id) && money >= NextCost(id);

        /// <summary>Buys the next level if affordable. Returns the price paid (0 if not bought).</summary>
        public int TryBuy(UpgradeId id, int money)
        {
            if (!CanBuy(id, money)) return 0;
            int cost = NextCost(id);
            levels[(int)id]++;
            store.SetInt(Key(id), levels[(int)id]);
            store.Save();
            Purchased?.Invoke(id, levels[(int)id]);
            return cost;
        }

        public void ResetAll()
        {
            for (int i = 0; i < levels.Length; i++)
            {
                levels[i] = 0;
                store.SetInt(Key((UpgradeId)i), 0);
            }
            store.Save();
        }

        // ---- effects ----------------------------------------------------------------------
        public int AnchorageCount => 3 + Level(UpgradeId.InspectionBuoy);
        public float DockFeeMultiplier => 1f + 0.15f * Level(UpgradeId.ContainerCranes);
        public float PatienceMultiplier => 1f + 0.25f * Level(UpgradeId.CaptainsLounge);
        public bool HasRecordsTerminal => Level(UpgradeId.RecordsTerminal) > 0;
        public int WrongApprovalFine => Level(UpgradeId.CoastGuardCutter) > 0 ? 100 : 200;
        public float LightBudgetMultiplier => 1f + 0.2f * Level(UpgradeId.FresnelLens);

        public static string Key(UpgradeId id) => "lh.upgrade." + id;
    }
}
