using System;
using System.Collections.Generic;
using TreasureHunt.Gameplay.Models;
using TreasureHunt.Rewards;
using TreasureHunt.UI;

namespace TreasureHunt.EditMode.Tests
{
    internal enum GameScreen
    {
        Loading, LoadError, Idle, Playing, Result
    }

    internal sealed class FakeGameView : IGameView
    {
        public GameScreen Screen { get; private set; }
        public int GameplayShowCount { get; private set; }
        public bool CanRetry { get; private set; }
        public ChestState[] Chests { get; private set; }
        public List<(int ChestId, float Progress)> ProgressUpdates { get; } = new();
        public int Attempts { get; private set; }
        public Dictionary<RewardType, long> Balances { get; } = new();
        public RoundResult? Result { get; private set; }
        public (RewardType Type, int Amount)? Prize { get; private set; }

        public event Action ScreenChanged;
        public event Action StartClicked;
        public event Action RestartClicked;
        public event Action RetryClicked;
        public event Action<int> ChestClicked;

        public void Retry() => RetryClicked?.Invoke();
        public void StartGame() => StartClicked?.Invoke();
        public void Restart() => RestartClicked?.Invoke();
        public void SelectChest(int id) => ChestClicked?.Invoke(id);

        public void ShowLoading()
        {
            CanRetry = false;
            Show(GameScreen.Loading);
        }

        public void ShowLoadingError(bool canRetry)
        {
            CanRetry = canRetry;
            Show(GameScreen.LoadError);
        }

        public void ShowStart() => Show(GameScreen.Idle);

        public void ShowGameplay()
        {
            GameplayShowCount++;
            Prize = null;
            Result = null;
            Show(GameScreen.Playing);
        }

        public void ShowWin(RewardType type, int amount)
        {
            Prize = (type, amount);
            Result = RoundResult.Won;
            Show(GameScreen.Result);
        }

        public void ShowLoss()
        {
            Prize = null;
            Result = RoundResult.Lost;
            Show(GameScreen.Result);
        }

        public void SetChestCount(int count)
        {
            if (Chests?.Length != count)
                Chests = new ChestState[count];
        }

        public void SetChestState(int chestId, ChestState state) => Chests[chestId] = state;
        public void SetOpeningProgress(int chestId, float progress) => ProgressUpdates.Add((chestId, progress));
        public void SetAttempts(int attempts) => Attempts = attempts;
        public void SetBalance(RewardType type, long balance) => Balances[type] = balance;

        private void Show(GameScreen screen)
        {
            Screen = screen;
            ScreenChanged?.Invoke();
        }
    }
}
