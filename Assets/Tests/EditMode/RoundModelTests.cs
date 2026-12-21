using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TreasureHunt.Gameplay.Models;
using TreasureHunt.Rewards;

namespace TreasureHunt.EditMode.Tests
{
    public sealed class RoundModelTests
    {
        private static readonly Reward Prize = new Reward(RewardType.Gems, 5);

        [Test]
        public void WinningOutcomeRejectsMissingReward()
        {
            Assert.Throws<ArgumentException>(() => new RoundOutcome(default));
        }

        [TestCase(0, 1, 0)]
        [TestCase(3, 0, 0)]
        [TestCase(3, 1, -1)]
        [TestCase(3, 1, 3)]
        public void RejectsInvalidSetup(int count, int attempts, int winner)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new RoundModel(count, attempts, winner, Prize));
        }

        [Test]
        public void RejectsMissingPrize()
        {
            Assert.Throws<ArgumentException>(() => new RoundModel(3, 2, 0, default));
        }

        [Test]
        public void StartsWithClosedChestsAndNoOutcome()
        {
            var round = new RoundModel(3, 2, 1, Prize);

            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, round.Chests.Select(chest => chest.Id));
            Assert.IsTrue(round.Chests.All(chest => chest.State == ChestState.Closed));
            Assert.AreEqual(2, round.RemainingAttempts);
            Assert.AreEqual(RoundResult.InProgress, round.Result);
            Assert.IsNull(round.Outcome);
        }

        [Test]
        public void SwitchingBackPublishesOnlyCompleteTransitions()
        {
            var round = new RoundModel(3, 2, 0, Prize);
            var first = round.Chests[0];
            var changes = new List<(int, ChestState)>();
            round.AttemptsChanged += _ => Assert.Fail("Switching must not spend an attempt.");
            foreach (var chest in round.Chests)
            {
                chest.StateChanged += (id, state) =>
                {
                    Assert.AreEqual(state, chest.State);
                    Assert.AreEqual(1, round.Chests.Count(item => item.State == ChestState.Opening));
                    changes.Add((id, state));
                };
            }

            Assert.IsTrue(round.TryStartOpening(0));
            Assert.IsTrue(round.TryStartOpening(1));
            Assert.IsTrue(round.TryStartOpening(0));

            Assert.AreSame(first, round.Chests[0]);
            CollectionAssert.AreEqual(new[]
            {
                (0, ChestState.Opening),
                (0, ChestState.Closed), (1, ChestState.Opening),
                (1, ChestState.Closed), (0, ChestState.Opening)
            }, changes);
            Assert.AreEqual(ChestState.Opening, round.Chests[0].State);
            Assert.AreEqual(ChestState.Closed, round.Chests[1].State);
            Assert.AreEqual(2, round.RemainingAttempts);
            Assert.IsNull(round.Outcome);
        }

        [Test]
        public void CancellingWinnerIsIdempotentAndDoesNotSpendAttempt()
        {
            var round = new RoundModel(1, 2, 0, Prize);
            var states = new List<ChestState>();
            round.Chests[0].StateChanged += (_, state) => states.Add(state);
            round.AttemptsChanged += _ => Assert.Fail("Cancelling or winning must not spend an attempt.");
            round.TryStartOpening(0);
            round.CancelOpening();
            round.CancelOpening();

            Assert.AreEqual(ChestState.Closed, round.Chests[0].State);
            Assert.AreEqual(2, round.RemainingAttempts);
            Assert.IsNull(round.Outcome);
            Assert.Throws<InvalidOperationException>(() => round.ResolveOpening());
            Assert.IsTrue(round.TryStartOpening(0));
            Assert.AreEqual(RoundResult.Won, round.ResolveOpening()?.Result);
            CollectionAssert.AreEqual(new[]
            {
                ChestState.Opening, ChestState.Closed, ChestState.Opening, ChestState.Winning
            }, states);
        }

        [TestCase(-1)]
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(3)]
        public void InvalidSelectionPreservesActiveOpening(int selectedId)
        {
            var round = new RoundModel(3, 2, 2, Prize);
            round.TryStartOpening(0);
            Assert.IsNull(round.ResolveOpening());
            round.TryStartOpening(1);
            round.AttemptsChanged += _ => Assert.Fail("Rejected input changed attempts.");
            foreach (var chest in round.Chests)
                chest.StateChanged += (_, _) => Assert.Fail("Rejected input changed a chest.");

            Assert.IsFalse(round.TryStartOpening(selectedId));
            Assert.AreEqual(ChestState.Empty, round.Chests[0].State);
            Assert.AreEqual(ChestState.Opening, round.Chests[1].State);
            Assert.AreEqual(1, round.RemainingAttempts);
        }

        [Test]
        public void MissPublishesUpdatedAttemptsAndFinalOutcome()
        {
            var round = new RoundModel(3, 2, 2, Prize);
            var updates = new List<int>();
            round.AttemptsChanged += remaining =>
            {
                Assert.AreEqual(remaining, round.RemainingAttempts);
                Assert.AreEqual(remaining == 0 ? RoundResult.Lost : RoundResult.InProgress, round.Result);
                updates.Add(remaining);
            };

            round.TryStartOpening(0);
            Assert.IsNull(round.ResolveOpening());
            round.TryStartOpening(1);
            Assert.AreEqual(RoundResult.Lost, round.ResolveOpening()?.Result);

            CollectionAssert.AreEqual(new[] { 1, 0 }, updates);
        }

        [TestCase(1, RoundResult.Won, 1)]
        [TestCase(2, RoundResult.Lost, 0)]
        public void LastAttemptEndsRoundExactlyOnce(int lastId, RoundResult expected, int remaining)
        {
            var round = new RoundModel(4, 2, 1, Prize);
            round.TryStartOpening(0);
            round.ResolveOpening();
            round.TryStartOpening(lastId);

            var outcome = round.ResolveOpening();
            Assert.AreEqual(expected, outcome?.Result);
            Assert.AreEqual(round.Outcome, outcome);
            Assert.IsFalse(round.TryStartOpening(3));
            Assert.Throws<InvalidOperationException>(() => round.ResolveOpening());
            round.CancelOpening();

            Assert.AreEqual(expected, round.Result);
            Assert.AreEqual(remaining, round.RemainingAttempts);
            Assert.AreEqual(expected == RoundResult.Won ? ChestState.Winning : ChestState.Empty,
                round.Chests[lastId].State);
            Assert.AreEqual(expected == RoundResult.Won ? Prize : (Reward?)null, round.Outcome.Value.Reward);
        }
    }
}
