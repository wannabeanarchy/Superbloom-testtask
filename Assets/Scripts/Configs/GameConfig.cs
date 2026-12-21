using System;
using System.Collections.Generic;
using TreasureHunt.Rewards;

namespace TreasureHunt.Configs
{
    public sealed class GameConfig
    {
        public int ChestCount { get; }
        public int MaxAttempts { get; }
        public float OpeningDuration { get; }
        public IReadOnlyList<RewardConfig> Rewards { get; }

        public GameConfig(int chestCount, int maxAttempts, float openingDuration,
            IEnumerable<RewardConfig> rewards)
        {
            if (chestCount <= 0)
                throw new ArgumentOutOfRangeException(nameof(chestCount));
            if (maxAttempts <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxAttempts));
            if (!float.IsFinite(openingDuration) || openingDuration <= 0)
                throw new ArgumentOutOfRangeException(nameof(openingDuration));
            if (rewards == null)
                throw new ArgumentNullException(nameof(rewards));

            var snapshot = new List<RewardConfig>(rewards);
            ValidateRewards(snapshot);

            ChestCount = chestCount;
            MaxAttempts = maxAttempts;
            OpeningDuration = openingDuration;
            Rewards = snapshot.AsReadOnly();
        }

        private static void ValidateRewards(IEnumerable<RewardConfig> rewards)
        {
            var types = new HashSet<RewardType>();
            foreach (var reward in rewards)
            {
                if (!Enum.IsDefined(typeof(RewardType), reward.Type))
                    throw new ArgumentException($"Unknown reward type {reward.Type}.", nameof(rewards));
                if (!types.Add(reward.Type))
                    throw new ArgumentException($"Duplicate reward type {reward.Type}.", nameof(rewards));
                if (reward.MinAmount < 1 || reward.MaxAmount < reward.MinAmount)
                    throw new ArgumentException($"Invalid amount range for {reward.Type}.", nameof(rewards));
            }

            if (types.Count == 0)
                throw new ArgumentException("At least one reward is required.", nameof(rewards));
        }
    }
}
