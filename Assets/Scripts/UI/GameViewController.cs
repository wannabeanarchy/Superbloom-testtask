using System;
using TreasureHunt.Gameplay.Models;
using TreasureHunt.Rewards;

namespace TreasureHunt.UI
{
    public enum GameScreen
    {
        Loading,
        LoadError,
        Idle,
        Playing,
        Result
    }

    public sealed class GameViewController
    {
        public IReadOnlyWallet Wallet { get; }
        public GameScreen Screen { get; private set; }
        public RoundModel Round { get; private set; }
        public RoundOutcome? Outcome { get; private set; }
        public Exception LoadError { get; private set; }
        public bool CanRetry { get; private set; }

        public event Action ScreenChanged;
        public event Action RetryClicked;
        public event Action StartClicked;
        public event Action<int> ChestSelected;
        public event Action RestartClicked;

        public GameViewController(IReadOnlyWallet wallet)
        {
            Wallet = wallet;
        }

        public void Retry() => RetryClicked?.Invoke();
        public void StartGame() => StartClicked?.Invoke();
        public void SelectChest(int id) => ChestSelected?.Invoke(id);
        public void Restart() => RestartClicked?.Invoke();

        public void ShowLoading() => Show(GameScreen.Loading);
        public void ShowError(Exception error, bool canRetry) => Show(GameScreen.LoadError, error: error, canRetry: canRetry);
        public void ShowStart() => Show(GameScreen.Idle);
        public void ShowRound(RoundModel round) => Show(GameScreen.Playing, round);
        public void ShowResult(RoundOutcome outcome) => Show(GameScreen.Result, Round, outcome);

        private void Show(GameScreen screen, RoundModel round = null, RoundOutcome? outcome = null,
            Exception error = null, bool canRetry = false)
        {
            Screen = screen;
            Round = round;
            Outcome = outcome;
            LoadError = error;
            CanRetry = canRetry;
            ScreenChanged?.Invoke();
        }
    }
}
