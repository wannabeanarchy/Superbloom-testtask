using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using TreasureHunt.Configs;
using TreasureHunt.Gameplay;
using TreasureHunt.Gameplay.Models;
using TreasureHunt.Rewards;
using TreasureHunt.UI;

namespace TreasureHunt.StateMachine.States
{
    public sealed class PlayingState : IState
    {
        private readonly IGameConfigStorage _configStorage;
        private readonly RoundFactory _roundFactory;
        private readonly Wallet _wallet;
        private readonly GamePresenter _presenter;
        private readonly AsyncDelay _delay;

        private RoundModel _roundModel;
        private TimeSpan _openingDuration;
        private CancellationTokenSource _openingCts;

        public event Action<RoundOutcome> RoundFinished;

        public PlayingState(IGameConfigStorage configStorage, RoundFactory roundFactory,
            Wallet wallet, GamePresenter presenter, AsyncDelay delay)
        {
            _configStorage = configStorage;
            _roundFactory = roundFactory;
            _wallet = wallet;
            _presenter = presenter;
            _delay = delay;
        }

        public void Enter()
        {
            var config = _configStorage.Config;
            _openingDuration = config.OpeningDuration;
            _roundModel = _roundFactory.Create(config);

            _presenter.ChestSelected += OnChestSelected;
            _presenter.BindRound(_roundModel);
        }

        public void Exit()
        {
            _presenter.ChestSelected -= OnChestSelected;
            // Scene teardown may already have destroyed the chest buttons.
            _presenter.UnbindRound();
            CancelOpeningDelay();
            _roundModel.CancelOpening();
            _roundModel = null;
        }

        private void OnChestSelected(int chestId)
        {
            if (_roundModel.TryStartOpening(chestId))
                OpenChestAsync(chestId).Forget();
        }

        private void CancelOpeningDelay()
        {
            var previous = _openingCts;
            // Cancel can resume the previous operation synchronously. Invalidate it first.
            _openingCts = null;
            previous?.Cancel();
        }

        private async UniTask OpenChestAsync(int chestId)
        {
            CancelOpeningDelay();
            using var openingCts = new CancellationTokenSource();
            _openingCts = openingCts;

            void ReportProgress(float progress)
            {
                if (_openingCts == openingCts)
                    _presenter.SetOpeningProgress(chestId, progress);
            }

            try
            {
                await _delay(_openingDuration, ReportProgress, openingCts.Token);
            }
            catch (OperationCanceledException) when (openingCts.IsCancellationRequested)
            {
                return;
            }
            catch
            {
                if (_openingCts == openingCts)
                {
                    _openingCts = null;
                    _roundModel.CancelOpening();
                }

                throw;
            }

            // A late completion may refer to a chest that was selected again.
            if (_openingCts != openingCts)
                return;

            _openingCts = null;
            if (_roundModel.ResolveOpening() is RoundOutcome outcome)
                FinishRound(outcome);
        }

        private void FinishRound(RoundOutcome outcome)
        {
            if (outcome.Reward is Reward reward)
                _wallet.Add(reward);

            RoundFinished?.Invoke(outcome);
        }
    }
}
