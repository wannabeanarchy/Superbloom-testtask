using NUnit.Framework;
using TreasureHunt.Gameplay.Models;
using TreasureHunt.Rewards;
using TreasureHunt.UI;

namespace TreasureHunt.EditMode.Tests
{
    public sealed class GamePresenterTests
    {
        private static readonly Reward Prize = new Reward(RewardType.Coins, 10);

        [Test]
        public void ShowsExistingBalancesAndStopsListeningOnDispose()
        {
            var wallet = new Wallet();
            wallet.Add(Prize);
            var view = new FakeGameView();
            var presenter = new GamePresenter(view, wallet);
            Assert.IsEmpty(view.Balances);

            presenter.Initialize();
            presenter.Initialize();
            Assert.AreEqual(0, view.Balances[RewardType.Gems]);
            Assert.AreEqual(10, view.Balances[RewardType.Coins]);

            wallet.Add(Prize);
            Assert.AreEqual(20, view.Balances[RewardType.Coins]);
            presenter.Dispose();
            wallet.Add(Prize);
            Assert.AreEqual(20, view.Balances[RewardType.Coins]);
        }

        [Test]
        public void BindingUsesCurrentStateAndDetachesPreviousRound()
        {
            var view = new FakeGameView();
            using var presenter = new GamePresenter(view, new Wallet());
            presenter.Initialize();
            var oldRound = new RoundModel(3, 2, 0, Prize);
            oldRound.TryStartOpening(2);
            presenter.BindRound(oldRound);
            Assert.AreEqual(2, view.Attempts);
            Assert.AreEqual(ChestState.Opening, view.Chests[2]);

            presenter.BindRound(new RoundModel(1, 3, 0, Prize));
            oldRound.ResolveOpening();
            Assert.AreEqual(3, view.Attempts);
            CollectionAssert.AreEqual(new[] { ChestState.Closed }, view.Chests);
        }

        [Test]
        public void ResultDisplaysPrizeWithoutCreditingWallet()
        {
            var view = new FakeGameView();
            using var presenter = new GamePresenter(view, new Wallet());
            presenter.Initialize();
            presenter.ShowResult(new RoundOutcome(Prize));

            Assert.AreEqual((Prize.Type, Prize.Amount), view.Prize);
            Assert.AreEqual(0, view.Balances[Prize.Type]);
        }

        [Test]
        public void InvalidRoundKeepsCurrentSubscriptions()
        {
            var view = new FakeGameView();
            using var presenter = new GamePresenter(view, new Wallet());
            presenter.Initialize();
            var round = new RoundModel(2, 3, 0, Prize);
            presenter.BindRound(round);

            Assert.Throws<System.ArgumentNullException>(() => presenter.BindRound(null));
            round.TryStartOpening(1);
            Assert.AreEqual(ChestState.Opening, view.Chests[1]);
            round.ResolveOpening();
            Assert.AreEqual(2, view.Attempts);
        }

        [Test]
        public void UnbindingDetachesRoundButKeepsWalletUpdates()
        {
            var view = new FakeGameView();
            var wallet = new Wallet();
            using var presenter = new GamePresenter(view, wallet);
            presenter.Initialize();
            var round = new RoundModel(2, 3, 0, Prize);
            presenter.BindRound(round);
            presenter.UnbindRound();

            round.TryStartOpening(1);
            round.ResolveOpening();
            wallet.Add(Prize);
            Assert.AreEqual(ChestState.Closed, view.Chests[1]);
            Assert.AreEqual(3, view.Attempts);
            Assert.AreEqual(10, view.Balances[Prize.Type]);
        }

        [Test]
        public void LossDisplaysNoPrize()
        {
            var view = new FakeGameView();
            using var presenter = new GamePresenter(view, new Wallet());
            presenter.Initialize();
            presenter.ShowResult(RoundOutcome.Loss);

            Assert.AreEqual(RoundResult.Lost, view.Result);
            Assert.IsNull(view.Prize);
        }

        [Test]
        public void DisposeDetachesChestAndAttemptEvents()
        {
            var view = new FakeGameView();
            var presenter = new GamePresenter(view, new Wallet());
            presenter.Initialize();
            var round = new RoundModel(2, 3, 0, Prize);
            presenter.BindRound(round);
            presenter.Dispose();

            round.TryStartOpening(1);
            round.ResolveOpening();
            Assert.AreEqual(ChestState.Closed, view.Chests[1]);
            Assert.AreEqual(3, view.Attempts);
        }
    }
}
