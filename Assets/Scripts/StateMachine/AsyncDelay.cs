using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace TreasureHunt.StateMachine
{
    public delegate UniTask AsyncDelay(TimeSpan duration, Action<float> onProgress,
        CancellationToken cancellationToken);
}
