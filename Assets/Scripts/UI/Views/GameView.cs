using System;
using System.Collections.Generic;
using TMPro;
using TreasureHunt.Gameplay.Models;
using TreasureHunt.Rewards;
using UnityEngine;
using UnityEngine.UI;

namespace TreasureHunt.UI
{
    public sealed class GameView : MonoBehaviour, IGameView
    {
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _message;
        [SerializeField] private TMP_Text _attempts;
        [SerializeField] private Button _startButton;
        [SerializeField] private Button _retryButton;
        [SerializeField] private Button _restartButton;
        [SerializeField] private ScrollRect _board;
        [SerializeField] private ChestView _chestPrefab;
        [SerializeField] private Transform _wallet;
        [SerializeField] private RewardItemView _rewardPrefab;

        private readonly List<ChestView> _chests = new();
        private readonly Dictionary<RewardType, RewardItemView> _balances = new();

        public event Action StartClicked;
        public event Action RestartClicked;
        public event Action RetryClicked;
        public event Action<int> ChestClicked;

        private void Awake()
        {
            _startButton.onClick.AddListener(OnStartClicked);
            _restartButton.onClick.AddListener(OnRestartClicked);
            _retryButton.onClick.AddListener(OnRetryClicked);
        }

        private void OnDestroy()
        {
            _startButton.onClick.RemoveListener(OnStartClicked);
            _restartButton.onClick.RemoveListener(OnRestartClicked);
            _retryButton.onClick.RemoveListener(OnRetryClicked);
        }

        private void OnStartClicked() => StartClicked?.Invoke();
        private void OnRestartClicked() => RestartClicked?.Invoke();
        private void OnRetryClicked() => RetryClicked?.Invoke();

        public void ShowLoading() => ShowPanel("Treasure Hunt", "Loading...", null);

        public void ShowLoadingError(bool canRetry)
        {
            var message = canRetry ? "Loading took too long. Please try again." : "Game settings are unavailable.";
            ShowPanel("Unable to start", message, canRetry ? _retryButton : null);
        }

        public void ShowStart() =>
            ShowPanel("Treasure Hunt", "Find the winning chest before you run out of attempts.", _startButton);

        public void ShowGameplay()
        {
            SetHeader("Treasure Hunt", null);
            SetActiveButton(null);
            _board.gameObject.SetActive(true);
            _board.StopMovement();
            _board.content.anchoredPosition = Vector2.zero;
        }

        public void ShowWin(RewardType type, int amount) =>
            ShowResult("Treasure found!", $"+{amount:N0} {type}");

        public void ShowLoss() => ShowResult("Out of attempts", "Try your luck in a new round.");

        private void ShowResult(string title, string message)
        {
            foreach (var chest in _chests)
                chest.DisableInput();

            SetHeader(title, message);
            SetActiveButton(_restartButton);
        }

        private void ShowPanel(string title, string message, Button button)
        {
            _board.gameObject.SetActive(false);
            SetHeader(title, message);
            SetActiveButton(button);
        }

        private void SetHeader(string title, string message)
        {
            _title.text = title;
            _message.text = message;
            _message.gameObject.SetActive(message != null);
            _attempts.gameObject.SetActive(message == null);
        }

        private void SetActiveButton(Button activeButton)
        {
            _startButton.gameObject.SetActive(activeButton == _startButton);
            _restartButton.gameObject.SetActive(activeButton == _restartButton);
            _retryButton.gameObject.SetActive(activeButton == _retryButton);
        }

        public void SetChestCount(int count)
        {
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count));

            while (_chests.Count > count)
            {
                var last = _chests.Count - 1;
                _chests[last].gameObject.SetActive(false);
                Destroy(_chests[last].gameObject);
                _chests.RemoveAt(last);
            }

            while (_chests.Count < count)
            {
                var chest = Instantiate(_chestPrefab, _board.content);
                chest.Initialize(_chests.Count, OnChestClicked);
                _chests.Add(chest);
            }
        }

        private void OnChestClicked(int id) => ChestClicked?.Invoke(id);

        public void SetChestState(int chestId, ChestState state) => _chests[chestId].SetState(state);

        public void SetOpeningProgress(int chestId, float progress) =>
            _chests[chestId].SetProgress(progress);

        public void SetAttempts(int attempts) => _attempts.text = $"Attempts left: {attempts}";

        public void SetBalance(RewardType type, long balance)
        {
            if (!_balances.TryGetValue(type, out var item))
            {
                item = Instantiate(_rewardPrefab, _wallet);
                item.Initialize(type);
                _balances.Add(type, item);
            }

            item.SetBalance(balance);
        }
    }
}
