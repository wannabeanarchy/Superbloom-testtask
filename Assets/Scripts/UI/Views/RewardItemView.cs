using TMPro;
using TreasureHunt.Rewards;
using UnityEngine;

namespace TreasureHunt.UI
{
    public sealed class RewardItemView : MonoBehaviour
    {
        [SerializeField] private TMP_Text _currencyLabel;
        [SerializeField] private TMP_Text _balanceLabel;

        public void Initialize(RewardType type) => _currencyLabel.text = type.ToString();

        public void SetBalance(long balance) => _balanceLabel.text = balance.ToString("N0");
    }
}
