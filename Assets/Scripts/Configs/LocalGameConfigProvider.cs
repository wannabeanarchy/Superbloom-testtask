using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace TreasureHunt.Configs
{
    public sealed class LocalGameConfigProvider : IGameConfigProvider
    {
        private readonly GameConfigAsset _asset;

        public LocalGameConfigProvider(GameConfigAsset asset)
        {
            _asset = asset;
        }

        public UniTask<GameConfig> LoadAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_asset == null)
                throw new InvalidOperationException("The game configuration asset is missing.");

            return UniTask.FromResult(_asset.CreateSnapshot());
        }
    }
}
