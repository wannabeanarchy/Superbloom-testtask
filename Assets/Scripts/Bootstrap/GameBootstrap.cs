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
        private readonly GamePresenter _presenter;

        public GameBootstrap(GameConfigStorage configStorage, GameStateMachine stateMachine,
            GamePresenter presenter)
        {
            _configStorage = configStorage;
            _stateMachine = stateMachine;
            _presenter = presenter;
        }

        public async UniTask StartAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _presenter.Initialize();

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
                _presenter.ShowLoading();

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
                    UnityEngine.Debug.LogWarning($"Configuration load failed: {error}");
                    if (error is not TimeoutException)
                    {
                        _presenter.ShowLoadingError(canRetry: false);
                        return false;
                    }

                    await WaitForRetryAsync(cancellationToken);
                }
            }
        }

        private async UniTask WaitForRetryAsync(CancellationToken cancellationToken)
        {
            var retry = new UniTaskCompletionSource();
            void OnRetryClicked() => retry.TrySetResult();

            _presenter.RetryClicked += OnRetryClicked;
            try
            {
                _presenter.ShowLoadingError(canRetry: true);
                await retry.Task.AttachExternalCancellation(cancellationToken);
            }
            finally
            {
                _presenter.RetryClicked -= OnRetryClicked;
            }
        }
    }
}
