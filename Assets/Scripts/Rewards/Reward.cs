using System;

namespace TreasureHunt.Rewards
{
    public readonly struct Reward
    {
        public RewardType Type { get; }
        public int Amount { get; }

        // A default struct bypasses constructor validation.
        public bool IsValid => Amount > 0;

        public Reward(RewardType type, int amount)
        {
            if (!Enum.IsDefined(typeof(RewardType), type))
                throw new ArgumentOutOfRangeException(nameof(type));
            if (amount <= 0)
                throw new ArgumentOutOfRangeException(nameof(amount));

            Type = type;
            Amount = amount;
        }
    }
}
