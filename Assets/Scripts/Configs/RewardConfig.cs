using System;
using TreasureHunt.Rewards;
using UnityEngine;

namespace TreasureHunt.Configs
{
    [Serializable]
    public struct RewardConfig
    {
        [SerializeField] private RewardType _type;
        [SerializeField, Min(1)] private int _minAmount;
        [SerializeField, Min(1)] private int _maxAmount;

        public RewardType Type => _type;
        public int MinAmount => _minAmount;
        public int MaxAmount => _maxAmount;

        public RewardConfig(RewardType type, int minAmount, int maxAmount)
        {
            _type = type;
            _minAmount = minAmount;
            _maxAmount = maxAmount;
        }
    }
}
