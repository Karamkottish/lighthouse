using System;
using System.Collections.Generic;

namespace Lighthouse.Core
{
    public readonly struct DecisionResult
    {
        public readonly bool Correct;
        public readonly int MoneyDelta;
        public readonly string Headline;
        public readonly IReadOnlyList<Violation> Violations;

        public DecisionResult(bool correct, int moneyDelta, string headline, IReadOnlyList<Violation> violations)
        {
            Correct = correct;
            MoneyDelta = moneyDelta;
            Headline = headline;
            Violations = violations;
        }
    }

    /// <summary>
    /// Money and the score for clearance decisions. Payouts are tuned so that checking papers pays,
    /// approving everything barely breaks even, and guessing loses money (docs, formula 1).
    /// </summary>
    public sealed class ClearanceLedger
    {
        public const int TransitToll = 40;
        public const int CatchBounty = 50;
        public const int WrongApprovalFine = 200;
        public const int WrongDenialPenalty = 80;
        public const int TimeoutPenalty = 30;

        public int Money { get; private set; }
        public int Correct { get; private set; }
        public int Wrong { get; private set; }
        public int Missed { get; private set; }

        /// <summary>Upgrade effects (container cranes, coast guard cutter). Set by the director.</summary>
        public float DockFeeMultiplier { get; set; } = 1f;
        public int ApprovalFine { get; set; } = WrongApprovalFine;

        public ClearanceLedger(int startingMoney = 0) => Money = startingMoney;

        /// <summary>Base payout when a legitimate ship is approved: its dock fee, or the transit toll.</summary>
        public static int FeeFor(ShipProfile ship)
            => ship.Request == ClearanceRequest.Dock ? ship.TypeInfo.DockFee : TransitToll;

        /// <summary>Payout including upgrades (cranes raise dock fees, not transit tolls).</summary>
        public int Fee(ShipProfile ship)
            => ship.Request == ClearanceRequest.Dock
                ? (int)Math.Round(ship.TypeInfo.DockFee * DockFeeMultiplier)
                : TransitToll;

        /// <summary>Testing helper (Cheat context menu on the director).</summary>
        public void AddBonus(int amount) => Money += Math.Max(0, amount);

        /// <summary>Pay for an upgrade. Returns false (and changes nothing) if there isn't enough money.</summary>
        public bool Spend(int amount)
        {
            if (amount <= 0 || amount > Money) return false;
            Money -= amount;
            return true;
        }

        public DecisionResult Decide(ShipProfile ship, Regulations regs, bool approve)
        {
            List<Violation> violations = regs.Evaluate(ship);
            bool legit = violations.Count == 0;
            bool correct = approve == legit;
            int delta;
            string headline;

            if (approve && legit)
            {
                delta = Fee(ship);
                headline = ship.Request == ClearanceRequest.Dock
                    ? $"Correct: papers in order. Dock fee +${delta}"
                    : $"Correct: papers in order. Transit toll +${delta}";
            }
            else if (!approve && !legit)
            {
                delta = CatchBounty;
                headline = $"Correct: violation caught. Bounty +${delta}";
            }
            else if (approve)
            {
                delta = -ApprovalFine;
                headline = ApprovalFine < WrongApprovalFine
                    ? $"Wrong: you let a violator through. The coast guard caught it, fine reduced to -${ApprovalFine}"
                    : $"Wrong: you let a violator through. Fine -${ApprovalFine}";
            }
            else
            {
                delta = -WrongDenialPenalty;
                headline = $"Wrong: this ship was legitimate. Lost business -${WrongDenialPenalty}";
            }

            Money += delta;
            if (correct) Correct++; else Wrong++;
            return new DecisionResult(correct, delta, headline, violations);
        }

        /// <summary>The captain waited too long and left.</summary>
        public DecisionResult Timeout(ShipProfile ship, Regulations regs)
        {
            Money -= TimeoutPenalty;
            Missed++;
            return new DecisionResult(false, -TimeoutPenalty,
                $"{ship.ShipName} gave up waiting and left. -${TimeoutPenalty}", regs.Evaluate(ship));
        }
    }
}
