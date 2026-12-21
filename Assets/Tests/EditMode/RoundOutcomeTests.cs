using System;
using NUnit.Framework;
using TreasureHunt.Gameplay.Models;
using TreasureHunt.Rewards;

namespace TreasureHunt.EditMode.Tests
{
    public sealed class RoundOutcomeTests
    {
        [Test]
        public void LossHasNoReward()
        {
            var outcome = RoundOutcome.Loss;

            Assert.AreEqual(RoundResult.Lost, outcome.Result);
            Assert.IsNull(outcome.Reward);
        }

        [Test]
        public void WinCarriesTheAwardedReward()
        {
            var reward = new Reward(RewardType.Gems, 7);
            var outcome = new RoundOutcome(reward);

            Assert.AreEqual(RoundResult.Won, outcome.Result);
            Assert.AreEqual(reward, outcome.Reward);
        }

        [Test]
        public void WinRejectsDefaultReward()
        {
            Assert.Throws<ArgumentException>(() => new RoundOutcome(default));
        }
    }
}
