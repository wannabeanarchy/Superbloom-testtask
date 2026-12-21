using System;
using System.Collections.Generic;

namespace TreasureHunt.Rewards
{
    public sealed class Wallet : IReadOnlyWallet
    {
        private readonly Dictionary<RewardType, long> _balances = new();

        public event Action<RewardType, long> BalanceChanged;

        public long GetBalance(RewardType type)
        {
            return _balances.TryGetValue(type, out var balance) ? balance : 0L;
        }

        public void Add(Reward reward)
        {
            if (!reward.IsValid)
                throw new ArgumentException("A reward must have a positive amount.", nameof(reward));

            var balance = checked(GetBalance(reward.Type) + reward.Amount);
            _balances[reward.Type] = balance;
            BalanceChanged?.Invoke(reward.Type, balance);
        }
    }
}
