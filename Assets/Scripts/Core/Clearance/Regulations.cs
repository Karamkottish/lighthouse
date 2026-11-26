using System;
using System.Collections.Generic;

namespace Lighthouse.Core
{
    public enum ViolationCode
    {
        CrewOverCapacity,
        LicenseExpired,
        CargoMismatch,
        NameMismatch,
        DockingClosed,
        Embargo,
        Quarantine,
    }

    public readonly struct Violation
    {
        public readonly ViolationCode Code;
        public readonly string Message;

        public Violation(ViolationCode code, string message)
        {
            Code = code;
            Message = message;
        }

        public override string ToString() => Message;
    }

    public enum BulletinKind { None, DockingClosed, Embargo, Quarantine }

    /// <summary>
    /// The Harbor Bulletin for one shift: today's date, which checks are in force, and an optional daily notice.
    /// Evaluate() is the single source of truth for "is this ship legitimate?". The player sees the same
    /// rules on screen, so every correct answer can be worked out from the documents.
    /// </summary>
    public sealed class Regulations
    {
        public DateTime Today { get; set; }
        public bool CheckCrewCapacity { get; set; } = true;
        public bool CheckLicense { get; set; } = true;
        public bool CheckCargoMatchesType { get; set; }
        public bool CheckNameMatchesRegistry { get; set; }

        public BulletinKind Bulletin { get; set; } = BulletinKind.None;
        public ShipType ClosedType { get; set; }
        public CargoCategory EmbargoedCargo { get; set; }
        public string QuarantinedFlag { get; set; }

        /// <summary>All broken rules (empty list = legitimate). Cargo and bulletin rules only apply to DOCK requests.</summary>
        public List<Violation> Evaluate(ShipProfile s)
        {
            var list = new List<Violation>();
            ShipTypeInfo info = s.TypeInfo;
            bool docking = s.Request == ClearanceRequest.Dock;

            if (CheckCrewCapacity && s.CrewAboard > s.RegisteredCrewCapacity)
                list.Add(new Violation(ViolationCode.CrewOverCapacity,
                    $"Crew aboard ({s.CrewAboard}) exceeds the registered capacity ({s.RegisteredCrewCapacity})."));

            if (CheckLicense && s.Captain.LicenseExpiry.Date < Today.Date)
                list.Add(new Violation(ViolationCode.LicenseExpired,
                    $"Captain's license expired on {FormatDate(s.Captain.LicenseExpiry)} (today is {FormatDate(Today)})."));

            if (CheckNameMatchesRegistry && !string.Equals(s.ShipName, s.RegistryName, StringComparison.Ordinal))
                list.Add(new Violation(ViolationCode.NameMismatch,
                    $"Ship name \"{s.ShipName}\" does not match the registry (\"{s.RegistryName}\")."));

            if (docking && CheckCargoMatchesType)
            {
                foreach (ManifestLine line in s.Manifest)
                {
                    if (!info.Allows(line.Item.Category))
                    {
                        list.Add(new Violation(ViolationCode.CargoMismatch,
                            $"A {info.DisplayName.ToLowerInvariant()} may not carry {line.Item.Name.ToLowerInvariant()} ({CargoCatalog.CategoryName(line.Item.Category)})."));
                        break;
                    }
                }
            }

            if (docking)
            {
                switch (Bulletin)
                {
                    case BulletinKind.DockingClosed when s.Type == ClosedType:
                        list.Add(new Violation(ViolationCode.DockingClosed,
                            $"Bulletin: {ShipTypeInfo.Get(ClosedType).DisplayName.ToLowerInvariant()}s may transit but not dock today."));
                        break;
                    case BulletinKind.Embargo:
                        foreach (ManifestLine line in s.Manifest)
                        {
                            if (line.Item.Category == EmbargoedCargo)
                            {
                                list.Add(new Violation(ViolationCode.Embargo,
                                    $"Bulletin: embargo on {CargoCatalog.CategoryName(EmbargoedCargo)} ({line.Item.Name.ToLowerInvariant()} aboard)."));
                                break;
                            }
                        }
                        break;
                    case BulletinKind.Quarantine when s.Flag == QuarantinedFlag:
                        list.Add(new Violation(ViolationCode.Quarantine,
                            $"Bulletin: ships flagged {QuarantinedFlag} may not dock (health quarantine)."));
                        break;
                }
            }

            return list;
        }

        /// <summary>The rules as the player reads them on the Harbor Bulletin.</summary>
        public List<string> DescribeRules()
        {
            var rules = new List<string>();
            if (CheckCrewCapacity) rules.Add("Crew aboard must not exceed the registered crew capacity.");
            if (CheckLicense) rules.Add("The captain's license must not be expired.");
            if (CheckCargoMatchesType) rules.Add("DOCKING ships may only carry cargo that fits their type (see cargo guide).");
            if (CheckNameMatchesRegistry) rules.Add("The ship's name must match its registry certificate exactly.");
            switch (Bulletin)
            {
                case BulletinKind.DockingClosed:
                    rules.Add($"NOTICE: terminal closed. {ShipTypeInfo.Get(ClosedType).DisplayName}s may TRANSIT but not DOCK.");
                    break;
                case BulletinKind.Embargo:
                    rules.Add($"NOTICE: embargo on {CargoCatalog.CategoryName(EmbargoedCargo)}. Ships carrying it may not DOCK.");
                    break;
                case BulletinKind.Quarantine:
                    rules.Add($"NOTICE: health quarantine. Ships flagged {QuarantinedFlag} may not DOCK.");
                    break;
            }
            rules.Add("Transit ships only need valid papers (crew, license, name). Cargo rules apply to docking.");
            return rules;
        }

        public static string FormatDate(DateTime d) => d.ToString("dd MMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
    }
}
