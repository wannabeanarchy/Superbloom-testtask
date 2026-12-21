using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using TreasureHunt.Bootstrap;
using TreasureHunt.Configs;
using TreasureHunt.Gameplay;
using TreasureHunt.Gameplay.Models;
using TreasureHunt.Rewards;
using TreasureHunt.StateMachine;
using TreasureHunt.StateMachine.States;
using TreasureHunt.UI;

namespace TreasureHunt.EditMode.Tests
{
    public sealed class GameFlowTests
    {
        private readonly List<UniTaskCompletionSource> _delays = new();
        private readonly List<CancellationToken> _tokens = new();
        private readonly List<Action<float>> _progressReports = new();
        private TimeSpan _lastDuration;
        private Provider _provider;
        private GameBootstrap _bootstrap;
        private GameStateMachine _machine;
        private FakeGameView _view;
        private GamePresenter _presenter;

        [SetUp]
        public void SetUp()
        {
            _delays.Clear();
            _tokens.Clear();
            _progressReports.Clear();
            _lastDuration = default;
            _provider = new Provider();
            var storage = new GameConfigStorage(_provider);
            var wallet = new Wallet();
            _view = new FakeGameView();
            _presenter = new GamePresenter(_view, wallet);
            var random = new FirstIndexRandom();
            var factory = new RoundFactory(random, new RewardGenerator(random));
            var playing = new PlayingState(storage, factory, wallet, _presenter, Delay);
            _machine = new GameStateMachine(new IdleState(_presenter), playing, new ResultState(_presenter));
            _bootstrap = new GameBootstrap(storage, _machine, _presenter);
        }

        [TearDown]
        public void TearDown()
        {
            _machine.Dispose();
            _presenter.Dispose();
            foreach (var delay in _delays)
                delay.TrySetCanceled();
        }

        [Test]
        public async Task StartEntersIdleState()
        {
            await _bootstrap.StartAsync(default);

            Assert.AreEqual(GameScreen.Idle, _view.Screen);
            Assert.IsNull(_view.Chests);
        }

        [Test]
        public async Task StartTwiceThrows()
        {
            await _bootstrap.StartAsync(default);

            Assert.Throws<InvalidOperationException>(() => _machine.Start());
        }

        [Test]
        public void StartAfterDisposeThrows()
        {
            _machine.Dispose();

            Assert.Throws<ObjectDisposedException>(() => _machine.Start());
        }

        [Test]
        public async Task DoubleStartDoesNotCreateAnotherRound()
        {
            await _bootstrap.StartAsync(default);
            _view.StartGame();

            _view.StartGame();

            Assert.AreEqual(1, _view.GameplayShowCount);
        }

        [Test]
        public async Task RestartDuringPlayingIsIgnored()
        {
            await _bootstrap.StartAsync(default);
            _view.StartGame();
            _view.SelectChest(0);

            _view.Restart();

            Assert.AreEqual(1, _view.GameplayShowCount);
            Assert.IsFalse(_tokens[0].IsCancellationRequested);
            Assert.AreEqual(ChestState.Opening, _view.Chests[0]);
        }

        [Test]
        public async Task DisposeTwiceIsSafe()
        {
            await _bootstrap.StartAsync(default);
            _machine.Dispose();

            Assert.DoesNotThrow(() => _machine.Dispose());
            _view.StartGame();
            Assert.IsNull(_view.Chests);
        }

        [Test]
        public async Task MultipleRoundsDoNotAccumulateSubscriptions()
        {
            await _bootstrap.StartAsync(default);
            var screens = new List<GameScreen>();
            _view.ScreenChanged += () => screens.Add(_view.Screen);
            _view.StartGame();

            for (var i = 0; i < 3; i++)
            {
                if (i > 0)
                    _view.Restart();

                _view.SelectChest(0);
                Assert.AreEqual(i + 1, _delays.Count);
                _delays[i].TrySetResult();
                CollectionAssert.AreEqual(new[] { GameScreen.Playing, GameScreen.Result }, screens);
                screens.Clear();
            }

            Assert.AreEqual(15L, _view.Balances[RewardType.Gems]);
        }

        [Test]
        public async Task RetryStartsOnlyAfterSuccessfulLoad()
        {
            _provider.Failure = new TimeoutException();
            var startup = _bootstrap.StartAsync(default);
            Assert.AreEqual(GameScreen.LoadError, _view.Screen);
            _view.StartGame();
            Assert.IsNull(_view.Chests);

            _provider.Failure = null;
            _view.Retry();
            await startup;
            Assert.AreEqual(GameScreen.Idle, _view.Screen);
            Assert.IsFalse(_view.CanRetry);
            _view.StartGame();
            Assert.AreEqual(GameScreen.Playing, _view.Screen);
        }

        [Test]
        public async Task AlreadyCancelledStartupSkipsLoading()
        {
            _view.ScreenChanged += () => Assert.Fail("Cancelled startup changed the screen.");
            var startup = _bootstrap.StartAsync(new CancellationToken(true));
            Assert.IsTrue(await startup.SuppressCancellationThrow());
            Assert.IsEmpty(_view.Balances);
            Assert.AreEqual(0, _provider.Calls);
        }

        [Test]
        public async Task LateTimeoutAfterCancellationDoesNotShowError()
        {
            using var cancellation = new CancellationTokenSource();
            _provider.Pending = new UniTaskCompletionSource<GameConfig>();
            var startup = _bootstrap.StartAsync(cancellation.Token);
            Assert.IsTrue(_view.Balances.ContainsKey(RewardType.Coins));
            Assert.IsTrue(_view.Balances.ContainsKey(RewardType.Gems));
            cancellation.Cancel();
            _provider.Pending.TrySetException(new TimeoutException());

            Assert.IsTrue(await startup.SuppressCancellationThrow());
            Assert.AreEqual(GameScreen.Loading, _view.Screen);
        }

        [Test]
        public async Task InvalidConfigStopsStartupWithoutRetry()
        {
            _provider.Failure = new ArgumentException("Invalid reward range.");
            await _bootstrap.StartAsync(default);

            Assert.AreEqual(GameScreen.LoadError, _view.Screen);
            Assert.IsFalse(_view.CanRetry);
            _view.Retry();
            _view.StartGame();
            Assert.AreEqual(1, _provider.Calls);
            Assert.AreEqual(GameScreen.LoadError, _view.Screen);
        }

        [Test]
        public async Task RepeatedTimeoutsAllowOneAttemptPerClick()
        {
            _provider.Failure = new TimeoutException();
            var startup = _bootstrap.StartAsync(default);
            Assert.IsTrue(_view.CanRetry);
            _view.Retry();
            Assert.AreEqual(2, _provider.Calls);
            Assert.IsTrue(_view.CanRetry);

            _provider.Failure = null;
            _view.Retry();
            await startup;
            _view.Retry();
            Assert.AreEqual(3, _provider.Calls);
            Assert.AreEqual(GameScreen.Idle, _view.Screen);
            Assert.IsFalse(_view.CanRetry);
        }

        [Test]
        public async Task CancelledStartupIgnoresRetry()
        {
            using var cancellation = new CancellationTokenSource();
            _provider.Failure = new TimeoutException();
            var startup = _bootstrap.StartAsync(cancellation.Token);
            cancellation.Cancel();
            Assert.IsTrue(await startup.SuppressCancellationThrow());
            _provider.Failure = null;
            _view.Retry();
            Assert.AreEqual(GameScreen.LoadError, _view.Screen);
        }

        [Test]
        public async Task OnlyLastSelectionCanWinAndBalanceSurvivesRestart()
        {
            await _bootstrap.StartAsync(default);
            _view.StartGame();
            _view.SelectChest(0);
            _view.SelectChest(1);
            _view.SelectChest(0);
            _view.SelectChest(0);

            Assert.AreEqual(3, _delays.Count);
            Assert.IsTrue(_tokens[0].IsCancellationRequested);
            Assert.IsTrue(_tokens[1].IsCancellationRequested);
            Assert.IsFalse(_tokens[2].IsCancellationRequested);
            _delays[0].TrySetResult();
            _delays[1].TrySetResult();
            Assert.AreEqual(ChestState.Opening, _view.Chests[0]);
            Assert.AreEqual(1, _view.Attempts);
            Assert.AreEqual(0, _view.Balances[RewardType.Gems]);

            _delays[2].TrySetResult();
            Assert.AreEqual(GameScreen.Result, _view.Screen);
            Assert.AreEqual(RoundResult.Won, _view.Result);
            _view.Restart();
            Assert.AreEqual(2, _view.GameplayShowCount);
            Assert.That(_view.Chests, Is.All.EqualTo(ChestState.Closed));
            Assert.AreEqual(1, _view.Attempts);
            Assert.AreEqual(5, _view.Balances[RewardType.Gems]);
            _view.SelectChest(1);
            _delays[3].TrySetResult();
            Assert.AreEqual(RoundResult.Lost, _view.Result);
            Assert.AreEqual(5, _view.Balances[RewardType.Gems]);
        }

        [Test]
        public async Task DisposeCancelsOpeningAndDiscardsLateCompletion()
        {
            await _bootstrap.StartAsync(default);
            _view.StartGame();
            _view.SelectChest(0);
            var lastDisplayedState = _view.Chests[0];
            _machine.Dispose();
            Assert.IsTrue(_tokens[0].IsCancellationRequested);
            _delays[0].TrySetResult();
            Assert.AreEqual(lastDisplayedState, _view.Chests[0]);
            Assert.AreEqual(0, _view.Balances[RewardType.Gems]);
        }

        [Test]
        public async Task CancelledDelayDoesNotConsumeAttempt()
        {
            await _bootstrap.StartAsync(default);
            _view.StartGame();
            _view.SelectChest(1);
            _view.SelectChest(0);
            Assert.IsTrue(_tokens[0].IsCancellationRequested);
            _delays[0].TrySetCanceled(_tokens[0]);

            Assert.AreEqual(1, _view.Attempts);
            Assert.AreEqual(ChestState.Closed, _view.Chests[1]);
            _delays[1].TrySetResult();
            Assert.AreEqual(RoundResult.Won, _view.Result);
        }

        [Test]
        public async Task LateCancellationDoesNotCloseReselectedChest()
        {
            await _bootstrap.StartAsync(default);
            _view.StartGame();
            _view.SelectChest(0);
            _view.SelectChest(1);
            _view.SelectChest(0);
            _delays[0].TrySetCanceled(_tokens[0]);
            _delays[1].TrySetCanceled(_tokens[1]);

            Assert.AreEqual(ChestState.Opening, _view.Chests[0]);
            Assert.IsFalse(_tokens[2].IsCancellationRequested);
            _delays[2].TrySetResult();
            Assert.AreEqual(5, _view.Balances[RewardType.Gems]);
        }

        [Test]
        public async Task MissWithAttemptsRemainingKeepsPlaying()
        {
            _provider.MaxAttempts = 2;
            await _bootstrap.StartAsync(default);
            _view.StartGame();
            _view.SelectChest(1);
            _delays[0].TrySetResult();

            Assert.AreEqual(GameScreen.Playing, _view.Screen);
            Assert.AreEqual(1, _view.Attempts);
            Assert.IsNull(_view.Result);
            Assert.AreEqual(0, _view.Balances[RewardType.Gems]);
            _view.SelectChest(0);
            _delays[1].TrySetResult();
            Assert.AreEqual(RoundResult.Won, _view.Result);
        }

        [Test]
        public async Task InvalidSelectionDoesNotCancelActiveDelay()
        {
            _provider.MaxAttempts = 2;
            await _bootstrap.StartAsync(default);
            _view.StartGame();
            _view.SelectChest(1);
            _delays[0].TrySetResult();
            _view.SelectChest(0);
            _view.SelectChest(1);
            _view.SelectChest(-1);

            Assert.AreEqual(2, _delays.Count);
            Assert.IsFalse(_tokens[1].IsCancellationRequested);
            _delays[1].TrySetResult();
            Assert.AreEqual(RoundResult.Won, _view.Result);
        }

        [Test]
        public async Task OpeningUsesConfiguredDuration()
        {
            _provider.Duration = 1.25f;
            await _bootstrap.StartAsync(default);
            _view.StartGame();
            _view.SelectChest(0);

            Assert.AreEqual(TimeSpan.FromMilliseconds(1250), _lastDuration);
        }

        [Test]
        public async Task LateCompletionAfterRestartIsIgnored()
        {
            await _bootstrap.StartAsync(default);
            _view.StartGame();
            _view.SelectChest(0);
            _view.SelectChest(1);
            _delays[1].TrySetResult();
            _view.Restart();
            _view.SelectChest(0);
            _delays[0].TrySetResult();

            Assert.AreEqual(GameScreen.Playing, _view.Screen);
            Assert.AreEqual(ChestState.Opening, _view.Chests[0]);
            Assert.AreEqual(0, _view.Balances[RewardType.Gems]);
            _delays[2].TrySetResult();
            Assert.AreEqual(5, _view.Balances[RewardType.Gems]);
        }

        [Test]
        public async Task FailedDelayRestoresClosedChestAndAllowsRetry()
        {
            await _bootstrap.StartAsync(default);
            _view.StartGame();
            _view.SelectChest(0);
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Exception,
                "InvalidOperationException: Delay failed");
            _delays[0].TrySetException(new InvalidOperationException("Delay failed"));

            Assert.AreEqual(ChestState.Closed, _view.Chests[0]);
            Assert.AreEqual(1, _view.Attempts);
            _view.SelectChest(0);
            _delays[1].TrySetResult();
            Assert.AreEqual(RoundResult.Won, _view.Result);
        }

        [Test]
        public async Task ReselectingChestIgnoresProgressFromBothCancelledOpenings()
        {
            await _bootstrap.StartAsync(default);
            _view.StartGame();
            _view.SelectChest(0);
            _progressReports[0](0.7f);
            _view.SelectChest(1);
            _progressReports[1](0.4f);
            _view.SelectChest(0);
            _progressReports[2](0.2f);

            _progressReports[0](1f);
            _progressReports[1](0.9f);
            _delays[0].TrySetResult();
            _delays[1].TrySetCanceled(_tokens[1]);
            _progressReports[2](0.5f);

            CollectionAssert.AreEqual(new[] { (0, 0.7f), (1, 0.4f), (0, 0.2f), (0, 0.5f) },
                _view.ProgressUpdates);
            Assert.AreEqual(1, _view.Attempts);
            Assert.AreEqual(ChestState.Opening, _view.Chests[0]);

            _delays[2].TrySetResult();
            _progressReports[2](1f);
            Assert.AreEqual(4, _view.ProgressUpdates.Count);
            Assert.AreEqual(RoundResult.Won, _view.Result);
        }

        [TestCase(1, 1, 1f)]
        [TestCase(5, 1, 2f)]
        [TestCase(5, 5, 1f)]
        [TestCase(5, 10, 1f)]
        [TestCase(30, 5, 1f)]
        [TestCase(9, 3, 0.1f)]
        [TestCase(9, 3, 10f)]
        public async Task ConfiguredRoundResolvesWithinAttemptLimit(int count, int attempts, float duration)
        {
            _provider.ChestCount = count;
            _provider.MaxAttempts = attempts;
            _provider.Duration = duration;
            await _bootstrap.StartAsync(default);
            _view.StartGame();
            Assert.AreEqual(count, _view.Chests.Length);
            Assert.AreEqual(attempts, _view.Attempts);

            // FirstIndexRandom places the treasure at zero. Try it last.
            var completed = Math.Min(count, attempts);
            for (var i = 0; i < completed; i++)
            {
                _view.SelectChest(count - 1 - i);
                Assert.AreEqual(TimeSpan.FromSeconds(duration), _lastDuration);
                _delays[i].TrySetResult();
            }

            Assert.AreEqual(attempts >= count ? RoundResult.Won : RoundResult.Lost, _view.Result);
        }

        private UniTask Delay(TimeSpan duration, Action<float> onProgress, CancellationToken token)
        {
            // Complete manually even after cancellation to exercise stale continuations.
            var delay = new UniTaskCompletionSource();
            _lastDuration = duration;
            _delays.Add(delay);
            _tokens.Add(token);
            _progressReports.Add(onProgress);
            return delay.Task;
        }

        private sealed class FirstIndexRandom : Random
        {
            public override int Next(int maxValue) => 0;
        }

        private sealed class Provider : IGameConfigProvider
        {
            public int ChestCount { get; set; } = 2;
            public int MaxAttempts { get; set; } = 1;
            public float Duration { get; set; } = 2f;
            public Exception Failure { get; set; }
            public UniTaskCompletionSource<GameConfig> Pending { get; set; }
            public int Calls { get; private set; }

            public UniTask<GameConfig> LoadAsync(CancellationToken cancellationToken)
            {
                Calls++;
                if (Pending != null)
                    return Pending.Task;
                if (Failure != null)
                    throw Failure;

                return UniTask.FromResult(new GameConfig(ChestCount, MaxAttempts, Duration,
                    new[] { new RewardConfig(RewardType.Gems, 5, 5) }));
            }
        }
    }
}
