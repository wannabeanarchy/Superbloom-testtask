using System;
using TreasureHunt.Gameplay.Models;
using TreasureHunt.Rewards;

namespace TreasureHunt.UI
{
    public interface IGameView
    {
        event Action StartClicked;
        event Action RestartClicked;
        event Action RetryClicked;
        event Action<int> ChestClicked;

        void ShowLoading();
        void ShowLoadingError(bool canRetry);
        void ShowStart();
        void ShowGameplay();
        void ShowWin(RewardType type, int amount);
        void ShowLoss();

        void SetChestCount(int count);
        void SetChestState(int chestId, ChestState state);
        void SetOpeningProgress(int chestId, float progress);
        void SetAttempts(int attempts);
        void SetBalance(RewardType type, long balance);
    }
}
