using System;

namespace Lighthouse.Core
{
    public enum ShipType { ContainerShip, OilTanker, FishingTrawler, PassengerFerry, Yacht }

    public enum CargoCategory
    {
        Electronics, AircraftParts, Machinery, Food, Medicine, Textiles, Vehicles,
        CrudeOil, RefinedFuel, Seafood, Passengers, PersonalEffects,
    }

    /// <summary>What the captain asks for: unload at our harbor, or just pass through the bay.</summary>
    public enum ClearanceRequest { Dock, Transit }

    /// <summary>
    /// Static facts about each ship type: what it is for, what it may carry, how big its crew is,
    /// what it pays to dock, and its size (for the 3D model). This is the "Cargo guide" the player reads.
    /// </summary>
    public sealed class ShipTypeInfo
    {
        public ShipType Type { get; }
        public string DisplayName { get; }
        public string Purpose { get; }          // shown as the badge: COMMERCIAL, ENERGY, FISHING, PASSENGER, PRIVATE
        public string NamePrefix { get; }       // MV, MT, FV, MS, SY: real maritime prefixes
        public int CrewMin { get; }
        public int CrewMax { get; }
        public CargoCategory[] AllowedCargo { get; }
        public int DockFee { get; }
        public float HullLength { get; }
        public float HullBeam { get; }
        public int Weight { get; }              // how common this type is in traffic
        public float TurnRate { get; }          // deg/s at full rudder: big ships turn slowly (docs/04, formula 3)
        public float Thrust { get; }            // u/s²: top speed = thrust / 0.5 (water drag)

        ShipTypeInfo(ShipType type, string name, string purpose, string prefix, int crewMin, int crewMax,
                     CargoCategory[] allowed, int dockFee, float length, float beam, int weight, float turnRate, float thrust)
        {
            Type = type; DisplayName = name; Purpose = purpose; NamePrefix = prefix;
            CrewMin = crewMin; CrewMax = crewMax; AllowedCargo = allowed; DockFee = dockFee;
            HullLength = length; HullBeam = beam; Weight = weight; TurnRate = turnRate; Thrust = thrust;
        }

        public bool Allows(CargoCategory c) => Array.IndexOf(AllowedCargo, c) >= 0;

        static readonly ShipTypeInfo[] All =
        {
            new ShipTypeInfo(ShipType.ContainerShip, "Container ship", "COMMERCIAL", "MV", 12, 24,
                new[] { CargoCategory.Electronics, CargoCategory.AircraftParts, CargoCategory.Machinery, CargoCategory.Food,
                        CargoCategory.Medicine, CargoCategory.Textiles, CargoCategory.Vehicles },
                150, 5.2f, 0.86f, 35, 28f, 1.5f),
            new ShipTypeInfo(ShipType.OilTanker, "Oil tanker", "ENERGY", "MT", 14, 28,
                new[] { CargoCategory.CrudeOil, CargoCategory.RefinedFuel }, 180, 5.6f, 0.95f, 15, 24f, 1.3f),
            new ShipTypeInfo(ShipType.FishingTrawler, "Fishing trawler", "FISHING", "FV", 4, 10,
                new[] { CargoCategory.Seafood }, 60, 2.4f, 0.65f, 20, 38f, 1.4f),
            new ShipTypeInfo(ShipType.PassengerFerry, "Passenger ferry", "PASSENGER", "MS", 10, 20,
                new[] { CargoCategory.Passengers }, 120, 4.4f, 0.85f, 15, 30f, 1.7f),
            new ShipTypeInfo(ShipType.Yacht, "Private yacht", "PRIVATE", "SY", 2, 6,
                new[] { CargoCategory.PersonalEffects }, 90, 2.8f, 0.62f, 15, 42f, 1.6f),
        };

        public static ShipTypeInfo Get(ShipType type) => All[(int)type];
        public static int Count => All.Length;
    }

    public readonly struct CargoItem
    {
        public readonly string Name;
        public readonly CargoCategory Category;
        public readonly string Unit;
        public readonly int Min;
        public readonly int Max;

        public CargoItem(string name, CargoCategory category, string unit, int min, int max)
        {
            Name = name; Category = category; Unit = unit; Min = min; Max = max;
        }
    }

    /// <summary>Real-world-style cargo: what actually moves through ports.</summary>
    public static class CargoCatalog
    {
        public static readonly CargoItem[] Items =
        {
            new CargoItem("Smartphones", CargoCategory.Electronics, "crates", 200, 1200),
            new CargoItem("Laptops", CargoCategory.Electronics, "crates", 100, 800),
            new CargoItem("Television sets", CargoCategory.Electronics, "crates", 100, 500),
            new CargoItem("Jet engine turbine blades", CargoCategory.AircraftParts, "crates", 10, 80),
            new CargoItem("Landing gear assemblies", CargoCategory.AircraftParts, "units", 2, 12),
            new CargoItem("Avionics units", CargoCategory.AircraftParts, "crates", 5, 40),
            new CargoItem("Industrial generators", CargoCategory.Machinery, "units", 2, 20),
            new CargoItem("Tractor engines", CargoCategory.Machinery, "units", 10, 60),
            new CargoItem("Bananas", CargoCategory.Food, "tonnes", 50, 400),
            new CargoItem("Coffee beans", CargoCategory.Food, "tonnes", 20, 200),
            new CargoItem("Frozen chicken", CargoCategory.Food, "tonnes", 30, 300),
            new CargoItem("Wheat grain", CargoCategory.Food, "tonnes", 200, 2000),
            new CargoItem("Vaccines (cold chain)", CargoCategory.Medicine, "crates", 20, 150),
            new CargoItem("Surgical supplies", CargoCategory.Medicine, "crates", 30, 200),
            new CargoItem("Cotton fabric", CargoCategory.Textiles, "bales", 100, 900),
            new CargoItem("Winter jackets", CargoCategory.Textiles, "crates", 50, 400),
            new CargoItem("Cars", CargoCategory.Vehicles, "units", 20, 300),
            new CargoItem("Motorcycles", CargoCategory.Vehicles, "units", 30, 200),
            new CargoItem("Crude oil", CargoCategory.CrudeOil, "tonnes", 20000, 120000),
            new CargoItem("Diesel", CargoCategory.RefinedFuel, "tonnes", 5000, 40000),
            new CargoItem("Jet fuel", CargoCategory.RefinedFuel, "tonnes", 5000, 30000),
            new CargoItem("Fresh tuna", CargoCategory.Seafood, "kg", 500, 6000),
            new CargoItem("Atlantic cod", CargoCategory.Seafood, "kg", 800, 9000),
            new CargoItem("Shrimp", CargoCategory.Seafood, "kg", 300, 3000),
            new CargoItem("Passengers", CargoCategory.Passengers, "people", 40, 420),
            new CargoItem("Passenger cars", CargoCategory.Passengers, "units", 10, 80),
            new CargoItem("Personal luggage", CargoCategory.PersonalEffects, "bags", 2, 20),
            new CargoItem("Guests", CargoCategory.PersonalEffects, "people", 1, 10),
        };

        public static string CategoryName(CargoCategory c) => c switch
        {
            CargoCategory.AircraftParts => "aircraft parts",
            CargoCategory.CrudeOil => "crude oil",
            CargoCategory.RefinedFuel => "refined fuel",
            CargoCategory.PersonalEffects => "personal effects",
            _ => c.ToString().ToLowerInvariant(),
        };
    }

    /// <summary>Fictional nations and ports, so the rules never point at real countries.</summary>
    public static class World
    {
        public static readonly string[] Flags =
            { "Valdoria", "Nordhavn", "Isla Corva", "Kestria", "Marhaven", "Sundar", "Ostrova", "Aldis", "Tamsin", "Oreland" };

        public static readonly string[] Ports =
            { "Port Halvard", "Sundar Bay", "Kestria City", "Marhaven Docks", "Aldis Roads", "New Tamsin" };

        public const string HomePort = "Lighthouse Port";
    }
}
