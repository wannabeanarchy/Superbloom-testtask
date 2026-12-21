using System;
using TreasureHunt.Configs;

namespace TreasureHunt.Rewards
{
    public sealed class RewardGenerator
    {
        private readonly Random _random;

        public RewardGenerator(Random random)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        public Reward Generate(GameConfig config)
        {
            if (config == null)
                throw new ArgumentNullException(nameof(config));

            var rewards = config.Rewards;
            var rewardConfig = rewards[_random.Next(rewards.Count)];

            // Sampling an offset keeps the upper bound inclusive even at int.MaxValue.
            var rangeSize = rewardConfig.MaxAmount - rewardConfig.MinAmount + 1;
            var amount = rewardConfig.MinAmount + _random.Next(rangeSize);

            return new Reward(rewardConfig.Type, amount);
        }
    }
}
