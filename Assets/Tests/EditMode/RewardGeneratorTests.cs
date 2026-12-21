using System;
using NUnit.Framework;
using TreasureHunt.Configs;
using TreasureHunt.Rewards;

namespace TreasureHunt.EditMode.Tests
{
    public sealed class RewardGeneratorTests
    {
        [TestCase(RewardType.Coins, 0)]
        [TestCase(RewardType.Gems, -1)]
        [TestCase((RewardType)999, 1)]
        public void RejectsInvalidRewards(RewardType type, int amount)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new Reward(type, amount));
        }

        [TestCase(false, RewardType.Gems, 5)]
        [TestCase(true, RewardType.Coins, int.MaxValue)]
        public void UsesConfiguredOrderAndInclusiveBounds(bool useLast, RewardType type, int amount)
        {
            var config = new GameConfig(9, 3, 2f, new[]
            {
                new RewardConfig(RewardType.Gems, 5, 12),
                new RewardConfig(RewardType.Coins, 1, int.MaxValue)
            });
            var generator = new RewardGenerator(new BoundaryRandom(useLast));

            var reward = generator.Generate(config);

            Assert.AreEqual(type, reward.Type);
            Assert.AreEqual(amount, reward.Amount);
        }

        [Test]
        public void SupportsFixedAmounts()
        {
            var config = new GameConfig(9, 3, 2f, new[] { new RewardConfig(RewardType.Gems, 7, 7) });
            var generator = new RewardGenerator(new Random(42));

            Assert.AreEqual(7, generator.Generate(config).Amount);
        }

        private sealed class BoundaryRandom : Random
        {
            private readonly bool _useLast;

            public BoundaryRandom(bool useLast)
            {
                _useLast = useLast;
            }

            public override int Next(int maxValue)
            {
                Assert.Greater(maxValue, 0);
                return _useLast ? maxValue - 1 : 0;
            }
        }
    }
}
