using System;
using Lighthouse.Core;

namespace Lighthouse.Game
{
    /// <summary>
    /// What the Upgrade Shop needs from whichever level is running: the purse, the upgrades, and a way to buy.
    /// Both ClearanceDirector (Level 1) and NightWatchDirector (Level 2) implement it, so one shop serves both levels.
    /// </summary>
    public interface IUpgradeShopBackend
    {
        int Money { get; }
        UpgradeState Upgrades { get; }
        bool BuyUpgrade(UpgradeId id);
        event Action<UpgradeId, int> UpgradeBought;
    }
}
