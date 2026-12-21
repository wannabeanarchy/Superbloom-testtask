using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NUnit.Framework;
using TMPro;
using TreasureHunt.Configs;
using TreasureHunt.DI;
using TreasureHunt.Gameplay.Models;
using TreasureHunt.Rewards;
using TreasureHunt.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;

namespace TreasureHunt.PlayMode.Tests
{
    public sealed class GameViewTests
    {
        private GameView _view;

        [UnitySetUp]
        public IEnumerator LoadGame()
        {
            yield return SceneManager.LoadSceneAsync("Game");
            _view = Object.FindFirstObjectByType<GameView>();
            Assert.IsNotNull(_view, "Game scene must contain an active GameView.");
            yield return WaitFor(() => _view.GetComponentInChildren<RewardItemView>() != null &&
                GameObject.Find("Start Game") != null, "wallet and Start Game button");
        }

        [Test]
        public void SwitchingChestsRestoresInputWithoutSpendingAttempts()
        {
            Click(Find<Button>("Start Game").gameObject);
            var attempts = Find<TMP_Text>("Attempts");
            var initial = attempts.text;
            var first = Chest(0);
            var second = Chest(1);
            var clicks = 0;
            _view.ChestClicked += _ => clicks++;

            Assert.IsTrue(first.interactable);
            Click(first.gameObject);
            Assert.IsFalse(first.interactable);
            Click(first.gameObject);
            Assert.AreEqual(1, clicks);

            Click(second.gameObject);
            Assert.IsTrue(first.interactable);
            Assert.IsFalse(second.interactable);
            Click(first.gameObject);
            Assert.IsFalse(first.interactable);
            Assert.IsTrue(second.interactable);
            Assert.AreEqual(3, clicks);
            Assert.AreEqual(initial, attempts.text);
        }

        [UnityTest]
        public IEnumerator SwitchingChestsResetsFillAndRestartsFromZero()
        {
            Click(Find<Button>("Start Game").gameObject);
            var first = Chest(0);
            var second = Chest(1);
            var a = Find<Image>("ProgressFill", first.transform);
            var b = Find<Image>("ProgressFill", second.transform);
            Assert.IsNull(a.sprite);
            Assert.AreEqual(Vector2.zero, a.rectTransform.anchorMin);
            Assert.AreEqual(Vector2.zero, a.rectTransform.offsetMin);
            Assert.AreEqual(Vector2.zero, a.rectTransform.offsetMax);
            first.GetComponent<ChestView>().SetProgress(1f);
            Assert.AreEqual(Vector2.one, a.rectTransform.anchorMax);
            Assert.AreEqual(first.image.rectTransform.rect, a.rectTransform.rect);
            Assert.IsFalse(a.raycastTarget);

            Click(first.gameObject);
            Assert.AreEqual(0f, a.rectTransform.anchorMax.y);
            yield return WaitFor(() => a.rectTransform.anchorMax.y > 0f, "progress on chest A");
            Assert.That(a.rectTransform.anchorMax.y, Is.GreaterThan(0f).And.LessThan(1f));

            Click(second.gameObject);
            Assert.AreEqual(0f, a.rectTransform.anchorMax.y);
            Assert.AreEqual(0f, b.rectTransform.anchorMax.y);
            yield return WaitFor(() => b.rectTransform.anchorMax.y > 0f, "progress on chest B");
            Assert.Greater(b.rectTransform.anchorMax.y, 0f);
            Assert.AreEqual(0f, a.rectTransform.anchorMax.y);

            Click(first.gameObject);
            Assert.AreEqual(0f, b.rectTransform.anchorMax.y);
            Assert.AreEqual(0f, a.rectTransform.anchorMax.y);
            yield return WaitFor(() => a.rectTransform.anchorMax.y > 0f, "progress on chest A");
            Assert.Greater(a.rectTransform.anchorMax.y, 0f);
            Assert.AreEqual(0f, b.rectTransform.anchorMax.y);
        }

        [UnityTest]
        public IEnumerator ReloadDuringOpeningStartsWithFreshView()
        {
            Click(Find<Button>("Start Game").gameObject);
            var chest = Chest(0);
            Click(chest.gameObject);
            Assert.IsFalse(chest.interactable);

            yield return LoadGame();

            Assert.IsTrue(chest == null);
            Click(Find<Button>("Start Game").gameObject);
            Assert.IsTrue(Chest(0).interactable);
            LogAssert.NoUnexpectedReceived();
        }

        [TestCase(ChestState.Empty)]
        [TestCase(ChestState.Winning)]
        public void RevealedChestBlocksInputAndNewRoundRestoresIt(ChestState state)
        {
            using var presenter = new GamePresenter(_view, new Wallet());
            presenter.Initialize();
            var reward = new Reward(RewardType.Coins, 10);
            var round = new RoundModel(2, 1, state == ChestState.Winning ? 0 : 1, reward);
            presenter.BindRound(round);
            var first = Chest(0);
            var lid = Find<RectTransform>("Lid", first.transform);
            var closed = lid.anchoredPosition;
            round.TryStartOpening(0);
            var outcome = round.ResolveOpening();

            Assert.IsFalse(first.interactable);
            Assert.Greater(lid.anchoredPosition.y, closed.y);
            presenter.UnbindRound();
            presenter.ShowResult(outcome.Value);
            Assert.IsFalse(Chest(1).interactable);
            Assert.IsNull(GameObject.Find("Attempts"));

            presenter.BindRound(new RoundModel(2, 2, 0, reward));
            Assert.IsTrue(first.interactable);
            Assert.IsTrue(Chest(1).interactable);
            Assert.AreEqual(closed, lid.anchoredPosition);
            Assert.AreEqual("Attempts left: 2", Find<TMP_Text>("Attempts").text);
        }

        [Test]
        public void ReinitializingChestReplacesCallback()
        {
            Click(Find<Button>("Start Game").gameObject);
            var chest = Chest(0).GetComponent<ChestView>();
            var calls = 0;
            chest.Initialize(1, _ => Assert.Fail("Previous callback invoked."));
            chest.Initialize(2, id =>
            {
                Assert.AreEqual(2, id);
                calls++;
            });

            Click(chest.gameObject);
            Assert.AreEqual(1, calls);
        }

        [Test]
        public void UpdatingBalanceReusesCurrencyItem()
        {
            var items = _view.GetComponentsInChildren<RewardItemView>();
            var coins = Balance("Coins");
            _view.SetBalance(RewardType.Coins, 42);

            Assert.AreEqual(items.Length, _view.GetComponentsInChildren<RewardItemView>().Length);
            Assert.AreEqual("42", coins.text);
        }

        [Test]
        public void LargeRewardUsesTheSameNumberFormatAsTheWallet()
        {
            const int amount = 10000;
            _view.SetBalance(RewardType.Coins, amount);
            _view.ShowWin(RewardType.Coins, amount);

            var balance = Balance(nameof(RewardType.Coins)).text;
            Assert.AreEqual(amount.ToString("N0"), balance);
            Assert.AreEqual($"+{balance} Coins", Find<TMP_Text>("Message").text);
        }

        [Test]
        public void WalletFitsThreeCountersWithoutOverlap()
        {
            var row = Find<RectTransform>("Balances");
            var template = row.GetComponentInChildren<RewardItemView>();
            while (row.childCount < 3)
                Object.Instantiate(template, row);

            Canvas.ForceUpdateCanvases();
            var previousRight = row.rect.xMin;
            foreach (RectTransform item in row)
            {
                var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(row, item);
                Assert.GreaterOrEqual(bounds.min.x, previousRight - 0.1f);
                Assert.LessOrEqual(bounds.max.x, row.rect.xMax + 0.1f);
                Assert.Greater(item.rect.width, 0f);
                previousRight = bounds.max.x;
                foreach (var label in item.GetComponentsInChildren<TMP_Text>())
                    Assert.IsFalse(label.isTextOverflowing, label.text);
            }
        }

        [UnityTest]
        public IEnumerator CompleteRoundAndPlayAgainPreservesWalletAndResetsBoard()
        {
            var scope = Object.FindFirstObjectByType<GameLifetimeScope>();
            var config = scope.Container.Resolve<IGameConfigStorage>().Config;
            var timeout = config.OpeningDuration.TotalSeconds / Mathf.Max(Time.timeScale, 0.01f) + 5;
            Assert.That(ReadBalances().Values, Is.All.EqualTo(0L));
            Click(Find<Button>("Start Game").gameObject);

            var attempts = Find<TMP_Text>("Attempts");
            var remaining = config.MaxAttempts;
            var count = config.ChestCount;
            Assert.AreEqual(count, Find<Transform>("Chests").childCount);
            Assert.AreEqual($"Attempts left: {remaining}", attempts.text);
            var won = false;
            for (var index = 0; index < count && remaining > 0; index++)
            {
                var chest = Chest(index);
                var label = Find<TMP_Text>("Label", chest.transform);
                Click(chest.gameObject);
                Assert.AreEqual("Opening...", label.text);
                yield return WaitFor(() => label.text != "Opening...", $"chest {index + 1} to open", timeout);
                Assert.IsFalse(chest.interactable);
                won = label.text == "Treasure!";
                if (won)
                    break;

                Assert.AreEqual("Empty", label.text);
                remaining--;
                if (remaining > 0)
                    Assert.AreEqual($"Attempts left: {remaining}", attempts.text);
            }

            Assert.IsTrue(won || remaining == 0, "Round ended before the last attempt.");
            Assert.AreEqual(won ? "Treasure found!" : "Out of attempts", Find<TMP_Text>("Title").text);
            var totals = ReadBalances();
            var credited = totals.Where(pair => pair.Value > 0).ToArray();
            Assert.AreEqual(won ? 1 : 0, credited.Length);
            if (won)
            {
                var prize = credited.Single();
                var range = config.Rewards.Single(reward => reward.Type == prize.Key);
                Assert.That(prize.Value, Is.InRange((long)range.MinAmount, (long)range.MaxAmount));
                Assert.AreEqual($"+{prize.Value:N0} {prize.Key}", Find<TMP_Text>("Message").text);
            }

            Click(Find<Button>("Play Again").gameObject);
            CollectionAssert.AreEquivalent(totals, ReadBalances());
            Assert.AreEqual($"Attempts left: {config.MaxAttempts}", Find<TMP_Text>("Attempts").text);
            Assert.AreEqual(count, Find<Transform>("Chests").childCount);
            for (var index = 0; index < count; index++)
            {
                var chest = Chest(index);
                Assert.IsTrue(chest.interactable);
                Assert.AreEqual($"Chest {index + 1}", Find<TMP_Text>("Label", chest.transform).text);
            }
        }

        private Dictionary<RewardType, long> ReadBalances()
        {
            var totals = new Dictionary<RewardType, long>();
            foreach (RewardType type in System.Enum.GetValues(typeof(RewardType)))
            {
                var text = Balance(type.ToString()).text;
                Assert.IsTrue(long.TryParse(text, NumberStyles.Integer | NumberStyles.AllowThousands,
                    CultureInfo.CurrentCulture, out var value), $"Invalid {type} balance: {text}");
                Assert.GreaterOrEqual(value, 0L);
                totals.Add(type, value);
            }

            Assert.AreEqual(totals.Count, _view.GetComponentsInChildren<RewardItemView>().Length);
            return totals;
        }

        private TMP_Text Balance(string currency)
        {
            var items = _view.GetComponentsInChildren<RewardItemView>();
            var item = System.Array.Find(items, entry =>
                Find<TMP_Text>("Currency", entry.transform).text == currency);
            Assert.IsNotNull(item, $"Missing wallet item for {currency}.");
            return Find<TMP_Text>("Balance", item.transform);
        }

        private static IEnumerator WaitFor(System.Func<bool> condition, string description,
            double timeoutSeconds = 10)
        {
            var deadline = Time.realtimeSinceStartupAsDouble + timeoutSeconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartupAsDouble >= deadline)
                    Assert.Fail($"Timed out after {timeoutSeconds}s waiting for {description}.");
                yield return null;
            }
        }

        private static T Find<T>(string name, Transform parent = null) where T : Component
        {
            var target = parent == null ? GameObject.Find(name) : parent.Find(name)?.gameObject;
            Assert.IsNotNull(target, $"Could not find '{name}' in {parent?.name ?? "the active scene"}.");
            var component = target.GetComponent<T>();
            Assert.IsNotNull(component, $"'{name}' needs a {typeof(T).Name} component.");
            return component;
        }

        private static Button Chest(int index)
        {
            var board = Find<Transform>("Chests");
            Assert.Less(index, board.childCount, $"Missing chest at index {index}.");
            var button = board.GetChild(index).GetComponent<Button>();
            Assert.IsNotNull(button, $"Chest {index + 1} needs a Button.");
            return button;
        }

        private static void Click(GameObject target)
        {
            var pointer = new PointerEventData(EventSystem.current);
            Assert.IsTrue(ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerClickHandler),
                $"No click handler on {target.name}.");
        }
    }
}
