using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using TreasureHunt.Configs;
using TreasureHunt.StateMachine;
using TreasureHunt.UI;
using VContainer.Unity;

namespace TreasureHunt.Bootstrap
{
    public sealed class GameBootstrap : IAsyncStartable
    {
        private readonly GameConfigStorage _configStorage;
        private readonly GameStateMachine _stateMachine;
        private readonly GameViewController _viewController;

        public GameBootstrap(GameConfigStorage configStorage, GameStateMachine stateMachine,
            GameViewController viewController)
        {
            _configStorage = configStorage;
            _stateMachine = stateMachine;
            _viewController = viewController;
        }

        public async UniTask StartAsync(CancellationToken cancellationToken)
        {
            if (!await InitializeConfigAsync(cancellationToken))
                return;

            cancellationToken.ThrowIfCancellationRequested();
            _stateMachine.Start();
        }

        private async UniTask<bool> InitializeConfigAsync(CancellationToken cancellationToken)
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                _viewController.ShowLoading();

                try
                {
                    await _configStorage.InitializeAsync(cancellationToken);
                    return true;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception error)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (error is not TimeoutException)
                    {
                        _viewController.ShowError(error, canRetry: false);
                        return false;
                    }

                    await WaitForRetryAsync(error, cancellationToken);
                }
            }
        }

        private async UniTask WaitForRetryAsync(Exception error, CancellationToken cancellationToken)
        {
            var retry = new UniTaskCompletionSource();
            void OnRetryClicked() => retry.TrySetResult();

            _viewController.RetryClicked += OnRetryClicked;
            try
            {
                _viewController.ShowError(error, canRetry: true);
                await retry.Task.AttachExternalCancellation(cancellationToken);
            }
            finally
            {
                _viewController.RetryClicked -= OnRetryClicked;
            }
        }
    }
}
