using System.Threading;
using Cysharp.Threading.Tasks;

namespace TreasureHunt.Configs
{
    public interface IGameConfigProvider
    {
        UniTask<GameConfig> LoadAsync(CancellationToken cancellationToken);
    }
}
