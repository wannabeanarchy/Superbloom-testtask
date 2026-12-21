using System;
using TreasureHunt.Configs;
using TreasureHunt.Gameplay.Models;
using TreasureHunt.Rewards;

namespace TreasureHunt.Gameplay
{
    public sealed class RoundFactory
    {
        private readonly Random _random;
        private readonly RewardGenerator _rewardGenerator;

        public RoundFactory(Random random, RewardGenerator rewardGenerator)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _rewardGenerator = rewardGenerator ?? throw new ArgumentNullException(nameof(rewardGenerator));
        }

        public RoundModel Create(GameConfig config)
        {
            if (config == null)
                throw new ArgumentNullException(nameof(config));

            var winningChestId = _random.Next(config.ChestCount);
            var reward = _rewardGenerator.Generate(config);

            return new RoundModel(config.ChestCount, config.MaxAttempts, winningChestId, reward);
        }
    }
}
