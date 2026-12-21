using System;
using TMPro;
using TreasureHunt.Gameplay.Models;
using UnityEngine;
using UnityEngine.UI;

namespace TreasureHunt.UI
{
    public sealed class ChestView : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private TMP_Text _label;
        [SerializeField] private Image _progressFill;
        [SerializeField] private Image _lid;
        [SerializeField] private Image _lock;
        [SerializeField] private Color _closedColor;
        [SerializeField] private Color _openingColor;
        [SerializeField] private Color _emptyColor;
        [SerializeField] private Color _winningColor;

        [SerializeField] private float _lidOpenOffset = 18f;

        private int _id;
        private Action<int> _onClick;
        private Vector2? _closedLidPosition;

        private void Awake() => _button.onClick.AddListener(OnClicked);

        private void OnDestroy() => _button.onClick.RemoveListener(OnClicked);

        private void OnClicked() => _onClick?.Invoke(_id);

        public void Initialize(int id, Action<int> onClick)
        {
            _id = id;
            _onClick = onClick;
            _closedLidPosition ??= _lid.rectTransform.anchoredPosition;
        }

        public void SetState(ChestState state)
        {
            var (color, label) = state switch
            {
                ChestState.Closed => (_closedColor, $"Chest {_id + 1}"),
                ChestState.Opening => (_openingColor, "Opening..."),
                ChestState.Empty => (_emptyColor, "Empty"),
                ChestState.Winning => (_winningColor, "Treasure!"),
                _ => throw new ArgumentOutOfRangeException(nameof(state))
            };

            var revealed = state == ChestState.Winning || state == ChestState.Empty;
            SetProgress(0f);
            _button.interactable = state == ChestState.Closed;
            _button.image.color = color;
            _label.text = label;
            _lock.gameObject.SetActive(!revealed);
            _lid.rectTransform.anchoredPosition = _closedLidPosition.Value
                + Vector2.up * (revealed ? _lidOpenOffset : 0f);
        }

        public void SetProgress(float progress) =>
            _progressFill.rectTransform.anchorMax = new Vector2(1f, Mathf.Clamp01(progress));

        public void DisableInput() => _button.interactable = false;
    }
}
