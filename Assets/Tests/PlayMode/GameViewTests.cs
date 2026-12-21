using System.Collections;
using NUnit.Framework;
using TMPro;
using TreasureHunt.Gameplay.Models;
using TreasureHunt.Rewards;
using TreasureHunt.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace TreasureHunt.PlayMode.Tests
{
    public sealed class GameViewTests
    {
        private GameView _view;

        [UnitySetUp]
        public IEnumerator LoadGame()
        {
            yield return SceneManager.LoadSceneAsync("Game");
            yield return null;
            yield return null;
            _view = Object.FindFirstObjectByType<GameView>();
        }

        [Test]
        public void SwitchingChestsRestoresInputWithoutSpendingAttempts()
        {
            Click(GameObject.Find("Start Game"));
            var attempts = GameObject.Find("Attempts").GetComponent<TMP_Text>();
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
            Click(GameObject.Find("Start Game"));
            var first = Chest(0);
            var second = Chest(1);
            var a = first.transform.Find("ProgressFill").GetComponent<Image>();
            var b = second.transform.Find("ProgressFill").GetComponent<Image>();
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
            yield return null;
            yield return null;
            Assert.That(a.rectTransform.anchorMax.y, Is.GreaterThan(0f).And.LessThan(1f));

            Click(second.gameObject);
            Assert.AreEqual(0f, a.rectTransform.anchorMax.y);
            Assert.AreEqual(0f, b.rectTransform.anchorMax.y);
            yield return null;
            yield return null;
            Assert.Greater(b.rectTransform.anchorMax.y, 0f);
            Assert.AreEqual(0f, a.rectTransform.anchorMax.y);

            Click(first.gameObject);
            Assert.AreEqual(0f, b.rectTransform.anchorMax.y);
            Assert.AreEqual(0f, a.rectTransform.anchorMax.y);
            yield return null;
            yield return null;
            Assert.Greater(a.rectTransform.anchorMax.y, 0f);
            Assert.AreEqual(0f, b.rectTransform.anchorMax.y);
        }

        [UnityTest]
        public IEnumerator ReloadDuringOpeningStartsWithFreshView()
        {
            Click(GameObject.Find("Start Game"));
            var chest = Chest(0);
            Click(chest.gameObject);
            Assert.IsFalse(chest.interactable);

            yield return SceneManager.LoadSceneAsync("Game");
            yield return null;
            yield return null;

            Assert.IsTrue(chest == null);
            Click(GameObject.Find("Start Game"));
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
            var lid = first.transform.Find("Lid").GetComponent<RectTransform>();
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
            Assert.AreEqual("Attempts left: 2", GameObject.Find("Attempts").GetComponent<TMP_Text>().text);
        }

        [Test]
        public void ReinitializingChestReplacesCallback()
        {
            Click(GameObject.Find("Start Game"));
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
            var coins = System.Array.Find(items, item =>
                item.transform.Find("Currency").GetComponent<TMP_Text>().text == "Coins");
            _view.SetBalance(RewardType.Coins, 42);

            Assert.AreEqual(items.Length, _view.GetComponentsInChildren<RewardItemView>().Length);
            Assert.AreEqual("42", coins.transform.Find("Balance").GetComponent<TMP_Text>().text);
        }

        private static Button Chest(int index) =>
            GameObject.Find("Chests").transform.GetChild(index).GetComponent<Button>();

        private static void Click(GameObject target)
        {
            var pointer = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerClickHandler);
        }
    }
}
