using TreasureHunt.Rewards;
using UnityEngine;

namespace TreasureHunt.Configs
{
    [CreateAssetMenu(fileName = "GameConfig", menuName = "Treasure Hunt/Game Config")]
    public sealed class GameConfigAsset : ScriptableObject
    {
        [SerializeField, Min(1)] private int _chestCount = 9;
        [SerializeField, Min(1)] private int _maxAttempts = 3;
        [SerializeField, Min(0.1f)] private float _openingDuration = 2f;
        [SerializeField] private RewardConfig[] _rewards =
        {
            new RewardConfig(RewardType.Coins, 10, 100),
            new RewardConfig(RewardType.Gems, 1, 10)
        };

        public GameConfig CreateSnapshot()
        {
            return new GameConfig(_chestCount, _maxAttempts, _openingDuration, _rewards);
        }
    }
}
