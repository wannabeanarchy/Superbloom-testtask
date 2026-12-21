using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TreasureHunt.Configs;
using TreasureHunt.Rewards;
using UnityEditor;

namespace TreasureHunt.EditMode.Tests
{
    public sealed class GameConfigTests
    {
        private static readonly RewardConfig Coins = new RewardConfig(RewardType.Coins, 10, 100);
        private static readonly RewardConfig Gems = new RewardConfig(RewardType.Gems, 1, 10);

        [TestCase(0, 3, 2f)]
        [TestCase(9, -1, 2f)]
        [TestCase(9, 3, 0f)]
        [TestCase(9, 3, -1f)]
        [TestCase(9, 3, float.Epsilon)]
        [TestCase(9, 3, float.MaxValue)]
        [TestCase(9, 3, float.NaN)]
        [TestCase(9, 3, float.PositiveInfinity)]
        public void RejectsInvalidRoundSettings(int count, int attempts, float duration)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new GameConfig(count, attempts, duration, new[] { Coins, Gems }));
        }

        [Test]
        public void ConvertsFractionalSecondsToDuration()
        {
            var config = new GameConfig(9, 3, 1.25f, new[] { Coins });
            Assert.AreEqual(TimeSpan.FromMilliseconds(1250), config.OpeningDuration);
        }

        [Test]
        public void RejectsNullRewards()
        {
            Assert.Throws<ArgumentNullException>(() => Create(null));
        }

        [Test]
        public void RejectsEmptyRewards()
        {
            Assert.Throws<ArgumentException>(() => Create());
        }

        [Test]
        public void RejectsDuplicateTypes()
        {
            Assert.Throws<ArgumentException>(() => Create(Coins, Coins));
        }

        [Test]
        public void RejectsUnknownType()
        {
            Assert.Throws<ArgumentException>(() => Create(new RewardConfig((RewardType)999, 1, 2)));
        }

        [TestCase(2, 1)]
        [TestCase(0, 1)]
        public void RejectsInvalidRange(int min, int max)
        {
            Assert.Throws<ArgumentException>(() => Create(new RewardConfig(RewardType.Gems, min, max)));
        }

        [TestCase(RewardType.Coins)]
        [TestCase(RewardType.Gems)]
        public void AcceptsSingleRewardType(RewardType type)
        {
            var config = Create(new RewardConfig(type, 1, 1));
            Assert.AreEqual(type, config.Rewards.Single().Type);
        }

        [Test]
        public void SnapshotIsIndependentOfSourceArray()
        {
            var rewards = new[] { Coins, Gems };
            var config = Create(rewards);
            rewards[0] = Gems;

            Assert.AreEqual(RewardType.Coins, config.Rewards[0].Type);
        }

        [Test]
        public async Task ShippedAssetIncludesCoinsAndGems()
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameConfigAsset>("Assets/ScriptableObjects/GameConfig.asset");
            Assert.IsNotNull(asset);
            var storage = new GameConfigStorage(new LocalGameConfigProvider(asset));

            await storage.InitializeAsync(default);

            CollectionAssert.IsSubsetOf(new[] { RewardType.Coins, RewardType.Gems },
                storage.Config.Rewards.Select(reward => reward.Type));
        }

        [Test]
        public async Task RejectsConcurrentAndRepeatedLoadsWithoutCallingProviderAgain()
        {
            var provider = new DeferredProvider();
            var storage = new GameConfigStorage(provider);
            var first = storage.InitializeAsync(default);

            AssertRejected(storage);
            Assert.AreEqual(1, provider.CallCount);

            var snapshot = Create(Coins);
            provider.Response.TrySetResult(snapshot);
            await first;

            AssertRejected(storage);
            Assert.AreEqual(1, provider.CallCount);
            Assert.AreSame(snapshot, storage.Config);
        }

        private static void AssertRejected(GameConfigStorage storage)
        {
            var attempt = storage.InitializeAsync(default).AsTask();
            Assert.IsTrue(attempt.IsFaulted, "Initialization should fail immediately.");
            Assert.IsInstanceOf<InvalidOperationException>(attempt.Exception.InnerException);
        }

        [Test]
        public async Task LateResponseAfterCancellationIsDiscardedAndRetrySucceeds()
        {
            var provider = new DeferredProvider();
            var storage = new GameConfigStorage(provider);
            using var cancellation = new CancellationTokenSource();
            var load = storage.InitializeAsync(cancellation.Token);

            cancellation.Cancel();
            provider.Response.TrySetResult(Create(Coins));

            Assert.IsTrue(await load.SuppressCancellationThrow());
            await VerifyRetry(storage, provider);
        }

        [Test]
        public async Task ProviderFailureAllowsRetry()
        {
            var provider = new DeferredProvider();
            var storage = new GameConfigStorage(provider);
            var load = storage.InitializeAsync(default).AsTask();
            var error = new TimeoutException();
            provider.Response.TrySetException(error);

            Assert.IsTrue(load.IsFaulted);
            Assert.AreSame(error, load.Exception.InnerException);
            await VerifyRetry(storage, provider);
        }

        private static async Task VerifyRetry(GameConfigStorage storage, DeferredProvider provider)
        {
            Assert.Throws<InvalidOperationException>(() => _ = storage.Config);
            var retryConfig = Create(Gems);
            provider.Response = new UniTaskCompletionSource<GameConfig>();
            provider.Response.TrySetResult(retryConfig);

            await storage.InitializeAsync(default);

            Assert.AreEqual(2, provider.CallCount);
            Assert.AreSame(retryConfig, storage.Config);
        }

        private static GameConfig Create(params RewardConfig[] rewards)
        {
            return new GameConfig(9, 3, 2f, rewards);
        }

        private sealed class DeferredProvider : IGameConfigProvider
        {
            public int CallCount { get; private set; }
            public UniTaskCompletionSource<GameConfig> Response { get; set; } = new();

            public UniTask<GameConfig> LoadAsync(CancellationToken cancellationToken)
            {
                // Simulate a remote response that arrives even after cancellation.
                CallCount++;
                return Response.Task;
            }
        }
    }
}
