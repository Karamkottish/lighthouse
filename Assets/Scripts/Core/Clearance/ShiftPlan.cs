using System;

namespace Lighthouse.Core
{
    public sealed class ShiftSettings
    {
        public int Shift { get; set; }
        public int ShipCount { get; set; }
        public float ViolationChance { get; set; }
        public float PatienceSeconds { get; set; }
        public float SpawnInterval { get; set; }
        public Regulations Regulations { get; set; }
        public string Briefing { get; set; }
    }

    /// <summary>
    /// Level 1 "Harbor Clearance": three shifts that introduce one rule family at a time,
    /// like a tutorial that never stops being the game.
    /// </summary>
    public static class ShiftPlan
    {
        public const int Level1Shifts = 3;
        static readonly DateTime FirstDay = new DateTime(2031, 3, 14);

        public static ShiftSettings Level1(int shift, int seed)
        {
            shift = Math.Clamp(shift, 1, Level1Shifts);
            var rng = new Random(seed ^ (shift * 7919));
            var regs = new Regulations
            {
                Today = FirstDay.AddDays(shift - 1),
                CheckCrewCapacity = true,
                CheckLicense = true,
                CheckCargoMatchesType = shift >= 2,
                CheckNameMatchesRegistry = shift >= 3,
            };

            if (shift >= 3)
            {
                switch (rng.Next(3))
                {
                    case 0:
                        regs.Bulletin = BulletinKind.DockingClosed;
                        regs.ClosedType = rng.Next(2) == 0 ? ShipType.OilTanker : ShipType.PassengerFerry;
                        break;
                    case 1:
                        regs.Bulletin = BulletinKind.Embargo;
                        CargoCategory[] embargoable = { CargoCategory.AircraftParts, CargoCategory.Electronics, CargoCategory.Vehicles };
                        regs.EmbargoedCargo = embargoable[rng.Next(embargoable.Length)];
                        break;
                    default:
                        regs.Bulletin = BulletinKind.Quarantine;
                        regs.QuarantinedFlag = World.Flags[rng.Next(World.Flags.Length)];
                        break;
                }
            }

            return shift switch
            {
                1 => new ShiftSettings
                {
                    Shift = 1, ShipCount = 6, ViolationChance = 0.3f, PatienceSeconds = 90f, SpawnInterval = 9f, Regulations = regs,
                    Briefing = "First shift, keeper. Check each captain's license and the crew count against the registry.",
                },
                2 => new ShiftSettings
                {
                    Shift = 2, ShipCount = 8, ViolationChance = 0.35f, PatienceSeconds = 75f, SpawnInterval = 8f, Regulations = regs,
                    Briefing = "New rule: docking ships may only carry cargo that fits their type. Use the cargo guide.",
                },
                _ => new ShiftSettings
                {
                    Shift = 3, ShipCount = 10, ViolationChance = 0.4f, PatienceSeconds = 65f, SpawnInterval = 7f, Regulations = regs,
                    Briefing = "Final shift: names must match the registry, and read today's NOTICE carefully.",
                },
            };
        }
    }
}
