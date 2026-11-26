using System;
using System.Collections.Generic;

namespace Lighthouse.Core
{
    public sealed class CaptainInfo
    {
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public int Age { get; set; }
        public int YearsAtSea { get; set; }
        public string LicenseNumber { get; set; }
        public DateTime LicenseExpiry { get; set; }
        public int PortraitSeed { get; set; }

        public string FullName => $"{FirstName} {LastName}";
    }

    public readonly struct ManifestLine
    {
        public readonly CargoItem Item;
        public readonly int Quantity;

        public ManifestLine(CargoItem item, int quantity)
        {
            Item = item;
            Quantity = quantity;
        }

        public override string ToString() => $"{Item.Name}: {Quantity:N0} {Item.Unit}";
    }

    /// <summary>
    /// Everything the papers say about one incoming ship. The player sees all of this in the dossier.
    /// Whether the ship is legitimate is NOT stored here: Regulations.Evaluate decides that from the facts,
    /// so the answer is always checkable by the player.
    /// </summary>
    public sealed class ShipProfile
    {
        public int Id { get; set; }
        public ShipType Type { get; set; }
        public string ShipName { get; set; }          // as painted on the hull / on the manifest
        public string RegistryName { get; set; }      // as written on the registry certificate
        public string RegistryNumber { get; set; }
        public string Flag { get; set; }
        public CaptainInfo Captain { get; set; }
        public int CrewAboard { get; set; }
        public int RegisteredCrewCapacity { get; set; }
        public ClearanceRequest Request { get; set; }
        public string Destination { get; set; }
        public List<ManifestLine> Manifest { get; } = new List<ManifestLine>();

        /// <summary>Debug/testing only: which violation the generator planted (null = legitimate).</summary>
        public ViolationCode? PlantedViolation { get; set; }

        public ShipTypeInfo TypeInfo => ShipTypeInfo.Get(Type);
    }
}
