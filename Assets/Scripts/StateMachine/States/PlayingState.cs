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
        private readonly GameViewController _viewController;
        private readonly AsyncDelay _delay;

        private RoundModel _roundModel;
        private TimeSpan _openingDuration;
        private CancellationTokenSource _openingCts;

        public event Action<RoundOutcome> RoundFinished;

        public PlayingState(IGameConfigStorage configStorage, RoundFactory roundFactory,
            Wallet wallet, GameViewController viewController, AsyncDelay delay)
        {
            _configStorage = configStorage;
            _roundFactory = roundFactory;
            _wallet = wallet;
            _viewController = viewController;
            _delay = delay;
        }

        public void Enter()
        {
            var config = _configStorage.Config;
            _openingDuration = TimeSpan.FromSeconds(config.OpeningDuration);
            _roundModel = _roundFactory.Create(config);

            _viewController.ChestSelected += OnChestSelected;
            _viewController.ShowRound(_roundModel);
        }

        public void Exit()
        {
            _viewController.ChestSelected -= OnChestSelected;
            CancelOpeningDelay();
            _roundModel.CancelOpening();
            _roundModel = null;
        }

        private void OnChestSelected(int chestId)
        {
            if (_roundModel.TryStartOpening(chestId))
                OpenChestAsync().Forget();
        }

        private void CancelOpeningDelay()
        {
            var previous = _openingCts;
            _openingCts = null;
            previous?.Cancel();
        }

        private async UniTask OpenChestAsync()
        {
            CancelOpeningDelay();
            using var openingCts = new CancellationTokenSource();
            _openingCts = openingCts;

            try
            {
                await _delay(_openingDuration, openingCts.Token);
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
