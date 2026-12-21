using System;
using TreasureHunt.Gameplay.Models;
using TreasureHunt.Rewards;

namespace TreasureHunt.UI
{
    public sealed class GamePresenter : IDisposable
    {
        private readonly IGameView _view;
        private readonly IReadOnlyWallet _wallet;
        private bool _initialized;
        private IReadOnlyRoundModel _roundModel;

        public event Action StartClicked
        {
            add => _view.StartClicked += value;
            remove => _view.StartClicked -= value;
        }

        public event Action RestartClicked
        {
            add => _view.RestartClicked += value;
            remove => _view.RestartClicked -= value;
        }

        public event Action RetryClicked
        {
            add => _view.RetryClicked += value;
            remove => _view.RetryClicked -= value;
        }

        public event Action<int> ChestSelected
        {
            add => _view.ChestClicked += value;
            remove => _view.ChestClicked -= value;
        }

        public GamePresenter(IGameView view, IReadOnlyWallet wallet)
        {
            _view = view;
            _wallet = wallet;
        }

        public void Initialize()
        {
            if (_initialized)
                return;

            foreach (RewardType type in Enum.GetValues(typeof(RewardType)))
                _view.SetBalance(type, _wallet.GetBalance(type));

            _wallet.BalanceChanged += _view.SetBalance;
            _initialized = true;
        }

        public void ShowLoading() => _view.ShowLoading();

        public void ShowLoadingError(bool canRetry) => _view.ShowLoadingError(canRetry);

        public void ShowStart() => _view.ShowStart();

        public void ShowRound(IReadOnlyRoundModel round)
        {
            if (round == null)
                throw new ArgumentNullException(nameof(round));

            UnbindRound();
            _roundModel = round;
            _view.SetChestCount(round.Chests.Count);
            foreach (var chest in round.Chests)
            {
                _view.SetChestState(chest.Id, chest.State);
                chest.StateChanged += _view.SetChestState;
            }

            _view.SetAttempts(round.RemainingAttempts);
            round.AttemptsChanged += _view.SetAttempts;
            _view.ShowGameplay();
        }

        public void SetOpeningProgress(int chestId, float progress) =>
            _view.SetOpeningProgress(chestId, progress);

        public void ShowResult(RoundOutcome outcome)
        {
            UnbindRound();
            if (outcome.Reward is Reward reward)
                _view.ShowWin(reward.Type, reward.Amount);
            else
                _view.ShowLoss();
        }

        internal void UnbindRound()
        {
            if (_roundModel == null)
                return;

            _roundModel.AttemptsChanged -= _view.SetAttempts;
            foreach (var chest in _roundModel.Chests)
                chest.StateChanged -= _view.SetChestState;

            _roundModel = null;
        }

        public void Dispose()
        {
            UnbindRound();
            _wallet.BalanceChanged -= _view.SetBalance;
        }
    }
}
