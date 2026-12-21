using System;
using System.Collections.Generic;
using NUnit.Framework;
using TreasureHunt.Rewards;

namespace TreasureHunt.EditMode.Tests
{
    public sealed class WalletTests
    {
        [Test]
        public void AccumulatesRewardsIndependentlyAcrossRounds()
        {
            var wallet = new Wallet();
            Assert.AreEqual(0L, wallet.GetBalance(RewardType.Gems));

            wallet.Add(new Reward(RewardType.Coins, int.MaxValue));
            wallet.Add(new Reward(RewardType.Gems, 2));
            wallet.Add(new Reward(RewardType.Coins, 1));

            Assert.AreEqual((long)int.MaxValue + 1, wallet.GetBalance(RewardType.Coins));
            Assert.AreEqual(2L, wallet.GetBalance(RewardType.Gems));
        }

        [Test]
        public void NotifiesOncePerCreditWithUpdatedTotal()
        {
            var wallet = new Wallet();
            IReadOnlyWallet view = wallet;
            var updates = new List<long>();
            view.BalanceChanged += (type, balance) =>
            {
                Assert.AreEqual(RewardType.Gems, type);
                Assert.AreEqual(balance, view.GetBalance(type));
                updates.Add(balance);
            };

            wallet.Add(new Reward(RewardType.Gems, 4));
            wallet.Add(new Reward(RewardType.Gems, 3));

            CollectionAssert.AreEqual(new long[] { 4, 7 }, updates);
        }

        [Test]
        public void RejectsDefaultRewardWithoutNotification()
        {
            var wallet = new Wallet();
            wallet.BalanceChanged += (_, _) => Assert.Fail("Unexpected balance change.");

            Assert.Throws<ArgumentException>(() => wallet.Add(default));
            Assert.AreEqual(0L, wallet.GetBalance(RewardType.Coins));
        }
    }
}
