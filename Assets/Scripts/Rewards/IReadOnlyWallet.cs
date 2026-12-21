using System;

namespace TreasureHunt.Rewards
{
    public interface IReadOnlyWallet
    {
        event Action<RewardType, long> BalanceChanged;

        long GetBalance(RewardType type);
    }
}
