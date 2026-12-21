using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace TreasureHunt.StateMachine
{
    internal static class ScaledDelay
    {
        public static async UniTask WaitAsync(TimeSpan duration, Action<float> onProgress,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var start = UnityEngine.Time.timeAsDouble;
            while (true)
            {
                await UniTask.NextFrame(cancellationToken);
                var elapsed = UnityEngine.Time.timeAsDouble - start;
                if (elapsed >= duration.TotalSeconds)
                {
                    onProgress(1f);
                    return;
                }

                onProgress((float)(elapsed / duration.TotalSeconds));
            }
        }
    }
}
