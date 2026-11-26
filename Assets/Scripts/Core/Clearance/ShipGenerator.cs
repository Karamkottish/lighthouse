using System;
using System.Collections.Generic;

namespace Lighthouse.Core
{
    /// <summary>
    /// Generates believable incoming ships from a seed (same seed = same ships, handy for testing).
    /// A ship is generated legitimate first; then, if asked, exactly ONE violation is planted that the
    /// current rules can detect. Every result is checked with Regulations.Evaluate, so legitimate ships
    /// never break a rule by accident and violators always break at least one.
    /// </summary>
    public sealed class ShipGenerator
    {
        static readonly string[] FirstNames =
        {
            "Amara", "Bjorn", "Carmen", "Dmitri", "Elena", "Farid", "Grace", "Hiroshi", "Ines", "Jonas",
            "Kwame", "Lucia", "Mateo", "Nadia", "Omar", "Priya", "Quentin", "Rosa", "Sven", "Tariq",
            "Uma", "Viktor", "Wen", "Yusuf", "Zofia", "Malik", "Astrid", "Rafael", "Leila", "Tomas",
        };

        static readonly string[] LastNames =
        {
            "Okafor", "Lindqvist", "Moreno", "Petrov", "Haddad", "Tanaka", "Silva", "Novak", "Brennan", "Kowalski",
            "Mensah", "Rossi", "Andersen", "Farouk", "Iyer", "Duarte", "Vasquez", "Kim", "Osei", "Nakamura",
            "Halvorsen", "Costa", "Bauer", "Rahman", "Ibarra", "Laurent", "Oyelaran", "Santos", "Varga", "Chen",
        };

        static readonly string[] NameAdjectives =
        {
            "Northern", "Silver", "Crimson", "Golden", "Morning", "Quiet", "Brave", "Atlantic", "Distant", "Steady",
            "Emerald", "Wandering", "Iron", "Bright", "Southern", "Restless",
        };

        static readonly string[] NameNouns =
        {
            "Star", "Gull", "Tide", "Horizon", "Harbor", "Petrel", "Meridian", "Current", "Albatross", "Compass",
            "Voyager", "Lantern", "Breeze", "Heron", "Anchor", "Dawn",
        };

        readonly Random rng;
        int nextId = 1;

        public ShipGenerator(int seed) => rng = new Random(seed);

        public ShipProfile Generate(Regulations regs, bool violator)
        {
            // Retry until the result matches what we asked for (almost always the first attempt).
            for (int attempt = 0; attempt < 50; attempt++)
            {
                ShipProfile ship = GenerateLegit(regs);
                if (violator && !PlantViolation(ship, regs)) continue;
                int found = regs.Evaluate(ship).Count;
                if (violator ? found >= 1 : found == 0)
                {
                    ship.Id = nextId++;
                    return ship;
                }
            }
            throw new InvalidOperationException("Could not generate a consistent ship for these regulations.");
        }

        ShipProfile GenerateLegit(Regulations regs)
        {
            ShipType type = PickType();
            ShipTypeInfo info = ShipTypeInfo.Get(type);

            var ship = new ShipProfile { Type = type };
            ship.Request = rng.NextDouble() < 0.65 ? ClearanceRequest.Dock : ClearanceRequest.Transit;
            if (regs.Bulletin == BulletinKind.DockingClosed && type == regs.ClosedType) ship.Request = ClearanceRequest.Transit;

            ship.Flag = Pick(World.Flags);
            if (ship.Request == ClearanceRequest.Dock && regs.Bulletin == BulletinKind.Quarantine)
                while (ship.Flag == regs.QuarantinedFlag) ship.Flag = Pick(World.Flags);

            ship.ShipName = $"{info.NamePrefix} {Pick(NameAdjectives)} {Pick(NameNouns)}";
            ship.RegistryName = ship.ShipName;
            ship.RegistryNumber = $"{ship.Flag.Substring(0, 2).ToUpperInvariant()}-{rng.Next(10000, 99999)}";
            ship.Destination = ship.Request == ClearanceRequest.Dock ? World.HomePort : Pick(World.Ports);

            ship.CrewAboard = rng.Next(info.CrewMin, info.CrewMax + 1);
            ship.RegisteredCrewCapacity = ship.CrewAboard + rng.Next(0, 5);

            int age = rng.Next(28, 67);
            ship.Captain = new CaptainInfo
            {
                FirstName = Pick(FirstNames),
                LastName = Pick(LastNames),
                Age = age,
                YearsAtSea = Math.Max(3, age - rng.Next(18, 24)),
                LicenseNumber = $"ML-{rng.Next(100000, 999999)}",
                LicenseExpiry = regs.Today.AddDays(rng.Next(10, 900)),
                PortraitSeed = rng.Next(),
            };

            FillManifest(ship, regs);
            return ship;
        }

        void FillManifest(ShipProfile ship, Regulations regs)
        {
            ship.Manifest.Clear();
            ShipTypeInfo info = ship.TypeInfo;
            int lines = ship.Type switch
            {
                ShipType.ContainerShip => rng.Next(2, 5),
                ShipType.PassengerFerry => 2,
                _ => rng.Next(1, 3),
            };

            var used = new HashSet<string>();
            for (int i = 0; i < lines * 4 && ship.Manifest.Count < lines; i++)
            {
                CargoItem item = PickItemIn(info.AllowedCargo);
                bool embargoed = ship.Request == ClearanceRequest.Dock && regs.Bulletin == BulletinKind.Embargo
                                 && item.Category == regs.EmbargoedCargo;
                if (embargoed || !used.Add(item.Name)) continue;
                ship.Manifest.Add(new ManifestLine(item, Quantity(item)));
            }
        }

        bool PlantViolation(ShipProfile ship, Regulations regs)
        {
            var options = new List<ViolationCode>();
            if (regs.CheckCrewCapacity) options.Add(ViolationCode.CrewOverCapacity);
            if (regs.CheckLicense) options.Add(ViolationCode.LicenseExpired);
            if (regs.CheckCargoMatchesType) options.Add(ViolationCode.CargoMismatch);
            if (regs.CheckNameMatchesRegistry) options.Add(ViolationCode.NameMismatch);
            if (regs.Bulletin == BulletinKind.DockingClosed) options.Add(ViolationCode.DockingClosed);
            if (regs.Bulletin == BulletinKind.Embargo) options.Add(ViolationCode.Embargo);
            if (regs.Bulletin == BulletinKind.Quarantine) options.Add(ViolationCode.Quarantine);
            if (options.Count == 0) return false;

            ViolationCode code = options[rng.Next(options.Count)];
            ship.PlantedViolation = code;
            switch (code)
            {
                case ViolationCode.CrewOverCapacity:
                    ship.RegisteredCrewCapacity = Math.Max(1, ship.CrewAboard - rng.Next(1, 5));
                    break;
                case ViolationCode.LicenseExpired:
                    ship.Captain.LicenseExpiry = regs.Today.AddDays(-rng.Next(1, 400));
                    break;
                case ViolationCode.NameMismatch:
                    ship.RegistryName = Misspell(ship.ShipName);
                    break;
                case ViolationCode.CargoMismatch:
                {
                    MakeDock(ship);
                    CargoItem wrong;
                    do { wrong = CargoCatalog.Items[rng.Next(CargoCatalog.Items.Length)]; }
                    while (ship.TypeInfo.Allows(wrong.Category)
                           || (regs.Bulletin == BulletinKind.Embargo && wrong.Category == regs.EmbargoedCargo));
                    ship.Manifest.Insert(rng.Next(ship.Manifest.Count + 1), new ManifestLine(wrong, Quantity(wrong)));
                    break;
                }
                case ViolationCode.DockingClosed:
                    ship.Type = regs.ClosedType;
                    MakeDock(ship);
                    ship.CrewAboard = Math.Clamp(ship.CrewAboard, ship.TypeInfo.CrewMin, ship.TypeInfo.CrewMax);
                    ship.RegisteredCrewCapacity = ship.CrewAboard + rng.Next(0, 5);
                    ship.ShipName = ship.RegistryName = $"{ship.TypeInfo.NamePrefix} {Pick(NameAdjectives)} {Pick(NameNouns)}";
                    FillManifest(ship, regs);
                    break;
                case ViolationCode.Embargo:
                {
                    if (ship.Type != ShipType.ContainerShip || !ShipTypeInfo.Get(ShipType.ContainerShip).Allows(regs.EmbargoedCargo))
                    {
                        if (!ShipTypeInfo.Get(ShipType.ContainerShip).Allows(regs.EmbargoedCargo)) return false;
                        ship.Type = ShipType.ContainerShip;
                        ship.ShipName = ship.RegistryName = $"MV {Pick(NameAdjectives)} {Pick(NameNouns)}";
                        ship.CrewAboard = Math.Clamp(ship.CrewAboard, ship.TypeInfo.CrewMin, ship.TypeInfo.CrewMax);
                        ship.RegisteredCrewCapacity = ship.CrewAboard + rng.Next(0, 5);
                    }
                    MakeDock(ship);
                    FillManifest(ship, regs);
                    CargoItem banned = PickItemIn(new[] { regs.EmbargoedCargo });
                    ship.Manifest.Insert(rng.Next(ship.Manifest.Count + 1), new ManifestLine(banned, Quantity(banned)));
                    break;
                }
                case ViolationCode.Quarantine:
                    MakeDock(ship);
                    ship.Flag = regs.QuarantinedFlag;
                    break;
            }
            return true;
        }

        void MakeDock(ShipProfile ship)
        {
            ship.Request = ClearanceRequest.Dock;
            ship.Destination = World.HomePort;
        }

        /// <summary>Change one letter in a word of the name (not the prefix): "Northern Star" → "Northem Star".</summary>
        string Misspell(string name)
        {
            char[] chars = name.ToCharArray();
            int start = name.IndexOf(' ') + 1;                    // skip "MV "
            for (int tries = 0; tries < 20; tries++)
            {
                int i = rng.Next(start + 1, chars.Length - 1);   // never the first letter of a word
                if (!char.IsLetter(chars[i]) || !char.IsLetter(chars[i + 1]) || chars[i] == chars[i + 1]) continue;
                (chars[i], chars[i + 1]) = (chars[i + 1], chars[i]);   // swap two neighbouring letters
                return new string(chars);
            }
            return name + "e";
        }

        ShipType PickType()
        {
            int total = 0;
            for (int i = 0; i < ShipTypeInfo.Count; i++) total += ShipTypeInfo.Get((ShipType)i).Weight;
            int roll = rng.Next(total);
            for (int i = 0; i < ShipTypeInfo.Count; i++)
            {
                roll -= ShipTypeInfo.Get((ShipType)i).Weight;
                if (roll < 0) return (ShipType)i;
            }
            return ShipType.ContainerShip;
        }

        CargoItem PickItemIn(CargoCategory[] categories)
        {
            var pool = new List<CargoItem>();
            foreach (CargoItem item in CargoCatalog.Items)
                if (Array.IndexOf(categories, item.Category) >= 0) pool.Add(item);
            return pool[rng.Next(pool.Count)];
        }

        int Quantity(CargoItem item)
        {
            int q = rng.Next(item.Min, item.Max + 1);
            // Round big numbers like a real manifest would (1,240 not 1,237).
            if (q >= 10000) return q / 1000 * 1000;
            if (q >= 1000) return q / 10 * 10;
            return q;
        }

        T Pick<T>(T[] array) => array[rng.Next(array.Length)];
    }
}
