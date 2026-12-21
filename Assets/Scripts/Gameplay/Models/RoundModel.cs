using System;
using System.Collections.Generic;
using TreasureHunt.Rewards;

namespace TreasureHunt.Gameplay.Models
{
    public sealed class RoundModel : IReadOnlyRoundModel
    {
        private readonly ChestModel[] _chests;
        private readonly ChestModel _winningChest;
        private readonly Reward _reward;

        private ChestModel _openingChest;

        public IReadOnlyList<IReadOnlyChestModel> Chests { get; }
        public int RemainingAttempts { get; private set; }
        public RoundOutcome? Outcome { get; private set; }
        public RoundResult Result => Outcome?.Result ?? RoundResult.InProgress;

        public event Action<int> AttemptsChanged;

        public RoundModel(int chestCount, int maxAttempts, int winningChestId, Reward reward)
        {
            if (chestCount <= 0)
                throw new ArgumentOutOfRangeException(nameof(chestCount));
            if (maxAttempts <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxAttempts));
            if (winningChestId < 0 || winningChestId >= chestCount)
                throw new ArgumentOutOfRangeException(nameof(winningChestId));
            if (!reward.IsValid)
                throw new ArgumentException("A round requires a valid reward.", nameof(reward));

            _reward = reward;
            RemainingAttempts = maxAttempts;

            _chests = new ChestModel[chestCount];
            for (var id = 0; id < chestCount; id++)
                _chests[id] = new ChestModel(id);

            _winningChest = _chests[winningChestId];
            Chests = Array.AsReadOnly(_chests);
        }

        public bool TryStartOpening(int chestId)
        {
            if (!CanOpen(chestId))
                return false;

            // Commit both changes before observers can read the round.
            var previous = _openingChest;
            if (previous != null)
                previous.State = ChestState.Closed;

            var selected = _chests[chestId];
            _openingChest = selected;
            selected.State = ChestState.Opening;

            previous?.NotifyStateChanged();
            selected.NotifyStateChanged();
            return true;
        }

        private bool CanOpen(int chestId)
        {
            return !Outcome.HasValue
                && chestId >= 0
                && chestId < _chests.Length
                && _chests[chestId].State == ChestState.Closed;
        }

        public void CancelOpening()
        {
            if (_openingChest == null)
                return;

            var chest = _openingChest;
            _openingChest = null;
            chest.State = ChestState.Closed;
            chest.NotifyStateChanged();
        }

        public RoundOutcome? ResolveOpening()
        {
            var chest = _openingChest ?? throw new InvalidOperationException("No chest is opening.");
            _openingChest = null;

            if (chest == _winningChest)
            {
                Outcome = new RoundOutcome(_reward);
                chest.State = ChestState.Winning;
                chest.NotifyStateChanged();
            }
            else
            {
                RemainingAttempts--;
                if (RemainingAttempts == 0)
                    Outcome = RoundOutcome.Loss;

                chest.State = ChestState.Empty;
                chest.NotifyStateChanged();
                AttemptsChanged?.Invoke(RemainingAttempts);
            }

            return Outcome;
        }
    }
}
