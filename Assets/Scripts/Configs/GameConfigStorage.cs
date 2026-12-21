using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace TreasureHunt.Configs
{
    public sealed class GameConfigStorage : IGameConfigStorage
    {
        private readonly IGameConfigProvider _provider;

        private GameConfig _config;
        private bool _isLoading;

        public GameConfig Config => _config ??
            throw new InvalidOperationException("Game configuration is not initialized.");

        public GameConfigStorage(IGameConfigProvider provider)
        {
            _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        }

        public async UniTask InitializeAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_config != null || _isLoading)
                throw new InvalidOperationException("Game configuration is already loaded or loading.");

            _isLoading = true;
            try
            {
                var config = await _provider.LoadAsync(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();

                _config = config ?? throw new InvalidOperationException("The provider returned no configuration.");
            }
            finally
            {
                _isLoading = false;
            }
        }
    }
}
