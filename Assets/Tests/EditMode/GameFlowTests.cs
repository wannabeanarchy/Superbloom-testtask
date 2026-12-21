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
        private readonly List<PendingDelay> _delays = new();
        private Provider _provider;
        private GameBootstrap _bootstrap;
        private GameStateMachine _machine;
        private FakeGameView _view;
        private GamePresenter _presenter;

        [SetUp]
        public void SetUp()
        {
            _delays.Clear();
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
                delay.Cancel();
        }

        [Test]
        public async Task StartupEntersIdleAndRejectsRepeatedStart()
        {
            await _bootstrap.StartAsync(default);

            Assert.AreEqual(GameScreen.Idle, _view.Screen);
            Assert.IsNull(_view.Chests);
            Assert.Throws<InvalidOperationException>(() => _machine.Start());
        }

        [Test]
        public async Task DisposedMachineIgnoresInputAndCannotRestart()
        {
            await _bootstrap.StartAsync(default);
            _machine.Dispose();

            Assert.DoesNotThrow(() => _machine.Dispose());
            Assert.Throws<ObjectDisposedException>(() => _machine.Start());
            _view.StartGame();
            Assert.IsNull(_view.Chests);
        }

        [Test]
        public async Task ActiveRoundIgnoresStartAndRestart()
        {
            await StartRoundAsync();
            _view.SelectChest(0);

            _view.StartGame();
            _view.Restart();

            Assert.AreEqual(1, _view.GameplayShowCount);
            Assert.IsFalse(_delays[0].Token.IsCancellationRequested);
            Assert.AreEqual(ChestState.Opening, _view.Chests[0]);
        }

        [Test]
        public async Task MultipleRoundsDoNotAccumulateSubscriptions()
        {
            await _bootstrap.StartAsync(default);
            var screens = new List<GameScreen>();
            _view.ScreenChanged += () => screens.Add(_view.Screen);
            _view.StartGame();

            var rounds = new[]
            {
                (Chest: 0, Result: RoundResult.Won, Balance: 5L),
                (Chest: 1, Result: RoundResult.Lost, Balance: 5L),
                (Chest: 0, Result: RoundResult.Won, Balance: 10L)
            };

            for (var i = 0; i < rounds.Length; i++)
            {
                if (i > 0)
                    _view.Restart();

                Assert.That(_view.Chests, Is.All.EqualTo(ChestState.Closed));
                Assert.AreEqual(1, _view.Attempts);
                _view.SelectChest(rounds[i].Chest);
                Assert.AreEqual(i + 1, _delays.Count);
                _delays[i].Complete();

                Assert.AreEqual(rounds[i].Result, _view.Result);
                Assert.AreEqual(rounds[i].Balance, _view.Balances[RewardType.Gems]);
                CollectionAssert.AreEqual(new[] { GameScreen.Playing, GameScreen.Result }, screens);
                screens.Clear();
            }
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
        public async Task RetryStartsGameOnlyAfterSuccessfulLoad()
        {
            _provider.Failure = new TimeoutException();
            var startup = _bootstrap.StartAsync(default);
            Assert.AreEqual(GameScreen.LoadError, _view.Screen);
            Assert.IsTrue(_view.CanRetry);
            _view.StartGame();
            Assert.IsNull(_view.Chests);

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
            _view.StartGame();
            Assert.AreEqual(GameScreen.Playing, _view.Screen);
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
        public async Task OnlyLatestOpeningCanResolveAfterReselection()
        {
            await StartRoundAsync();
            _view.SelectChest(0);
            _view.SelectChest(1);
            _view.SelectChest(0);
            _view.SelectChest(0);

            Assert.AreEqual(3, _delays.Count);
            Assert.IsTrue(_delays[0].Token.IsCancellationRequested);
            Assert.IsTrue(_delays[1].Token.IsCancellationRequested);
            Assert.IsFalse(_delays[2].Token.IsCancellationRequested);
            _delays[0].Complete();
            _delays[1].Complete();
            Assert.AreEqual(ChestState.Opening, _view.Chests[0]);
            Assert.AreEqual(1, _view.Attempts);
            Assert.AreEqual(0, _view.Balances[RewardType.Gems]);

            _delays[2].Complete();
            Assert.AreEqual(GameScreen.Result, _view.Screen);
            Assert.AreEqual(RoundResult.Won, _view.Result);
            Assert.AreEqual(5, _view.Balances[RewardType.Gems]);
        }

        [Test]
        public async Task DisposeCancelsOpeningAndDiscardsLateCompletion()
        {
            await StartRoundAsync();
            _view.SelectChest(0);
            var lastDisplayedState = _view.Chests[0];
            _machine.Dispose();
            Assert.IsTrue(_delays[0].Token.IsCancellationRequested);
            _delays[0].Complete();
            Assert.AreEqual(lastDisplayedState, _view.Chests[0]);
            Assert.AreEqual(0, _view.Balances[RewardType.Gems]);
        }

        [Test]
        public async Task LateCancellationPreservesCurrentOpeningAndAttempts()
        {
            await StartRoundAsync();
            _view.SelectChest(0);
            _view.SelectChest(1);
            _view.SelectChest(0);
            _delays[0].Cancel();
            _delays[1].Cancel();

            Assert.AreEqual(1, _view.Attempts);
            Assert.AreEqual(ChestState.Closed, _view.Chests[1]);
            Assert.AreEqual(ChestState.Opening, _view.Chests[0]);
            Assert.IsFalse(_delays[2].Token.IsCancellationRequested);
            _delays[2].Complete();
            Assert.AreEqual(RoundResult.Won, _view.Result);
            Assert.AreEqual(5, _view.Balances[RewardType.Gems]);
        }

        [Test]
        public async Task MissWithAttemptsRemainingKeepsPlaying()
        {
            _provider.MaxAttempts = 2;
            await StartRoundAsync();
            _view.SelectChest(1);
            _delays[0].Complete();

            Assert.AreEqual(GameScreen.Playing, _view.Screen);
            Assert.AreEqual(1, _view.Attempts);
            Assert.IsNull(_view.Result);
            Assert.AreEqual(0, _view.Balances[RewardType.Gems]);
            _view.SelectChest(0);
            _delays[1].Complete();
            Assert.AreEqual(RoundResult.Won, _view.Result);
        }

        [Test]
        public async Task InvalidSelectionDoesNotCancelActiveDelay()
        {
            _provider.MaxAttempts = 2;
            await StartRoundAsync();
            _view.SelectChest(1);
            _delays[0].Complete();
            _view.SelectChest(0);
            _view.SelectChest(1);
            _view.SelectChest(-1);

            Assert.AreEqual(2, _delays.Count);
            Assert.IsFalse(_delays[1].Token.IsCancellationRequested);
            _delays[1].Complete();
            Assert.AreEqual(RoundResult.Won, _view.Result);
        }

        [Test]
        public async Task LateCompletionAfterRestartIsIgnored()
        {
            await StartRoundAsync();
            _view.SelectChest(0);
            _view.SelectChest(1);
            _delays[1].Complete();
            _view.Restart();
            _view.SelectChest(0);
            _delays[0].Complete();

            Assert.AreEqual(GameScreen.Playing, _view.Screen);
            Assert.AreEqual(ChestState.Opening, _view.Chests[0]);
            Assert.AreEqual(0, _view.Balances[RewardType.Gems]);
            _delays[2].Complete();
            Assert.AreEqual(5, _view.Balances[RewardType.Gems]);
        }

        [Test]
        public async Task FailedDelayRestoresClosedChestAndAllowsRetry()
        {
            await StartRoundAsync();
            _view.SelectChest(0);
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Exception,
                "InvalidOperationException: Delay failed");
            _delays[0].Fail(new InvalidOperationException("Delay failed"));

            Assert.AreEqual(ChestState.Closed, _view.Chests[0]);
            Assert.AreEqual(1, _view.Attempts);
            _view.SelectChest(0);
            _delays[1].Complete();
            Assert.AreEqual(RoundResult.Won, _view.Result);
        }

        [Test]
        public async Task ReselectingChestIgnoresProgressFromBothCancelledOpenings()
        {
            await StartRoundAsync();
            _view.SelectChest(0);
            _delays[0].ReportProgress(0.7f);
            _view.SelectChest(1);
            _delays[1].ReportProgress(0.4f);
            _view.SelectChest(0);
            _delays[2].ReportProgress(0.2f);

            _delays[0].ReportProgress(1f);
            _delays[1].ReportProgress(0.9f);
            _delays[0].Complete();
            _delays[1].Cancel();
            _delays[2].ReportProgress(0.5f);

            CollectionAssert.AreEqual(new[] { (0, 0.7f), (1, 0.4f), (0, 0.2f), (0, 0.5f) },
                _view.ProgressUpdates);
            Assert.AreEqual(1, _view.Attempts);
            Assert.AreEqual(ChestState.Opening, _view.Chests[0]);

            _delays[2].Complete();
            _delays[2].ReportProgress(1f);
            Assert.AreEqual(4, _view.ProgressUpdates.Count);
            Assert.AreEqual(RoundResult.Won, _view.Result);
        }

        [TestCase(1, 1, 0.1f)]
        [TestCase(5, 1, 1.25f)]
        [TestCase(5, 5, 2f)]
        [TestCase(5, 10, 10f)]
        [TestCase(9, 3, 2f)]
        public async Task ConfiguredRoundResolvesWithinAttemptLimit(int count, int attempts, float duration)
        {
            _provider.ChestCount = count;
            _provider.MaxAttempts = attempts;
            _provider.Duration = duration;
            await StartRoundAsync();
            Assert.AreEqual(count, _view.Chests.Length);
            Assert.AreEqual(attempts, _view.Attempts);

            // FirstIndexRandom places the treasure at zero. Try it last.
            var completed = Math.Min(count, attempts);
            for (var i = 0; i < completed; i++)
            {
                _view.SelectChest(count - 1 - i);
                Assert.AreEqual(TimeSpan.FromSeconds(duration), _delays[i].Duration);
                _delays[i].Complete();
            }

            Assert.AreEqual(attempts >= count ? RoundResult.Won : RoundResult.Lost, _view.Result);
        }

        private async Task StartRoundAsync()
        {
            await _bootstrap.StartAsync(default);
            _view.StartGame();
        }

        private UniTask Delay(TimeSpan duration, Action<float> onProgress, CancellationToken token)
        {
            var delay = new PendingDelay(duration, onProgress, token);
            _delays.Add(delay);
            return delay.Task;
        }

        // Completion stays under test control even after cancellation is requested.
        private sealed class PendingDelay
        {
            private readonly UniTaskCompletionSource _completion = new();

            public TimeSpan Duration { get; }
            public Action<float> ReportProgress { get; }
            public CancellationToken Token { get; }
            public UniTask Task => _completion.Task;

            public PendingDelay(TimeSpan duration, Action<float> onProgress, CancellationToken token)
            {
                Duration = duration;
                ReportProgress = onProgress;
                Token = token;
            }

            public void Complete() => _completion.TrySetResult();
            public void Cancel() => _completion.TrySetCanceled(Token);
            public void Fail(Exception error) => _completion.TrySetException(error);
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
