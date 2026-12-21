using System;
using TreasureHunt.Rewards;

namespace TreasureHunt.Gameplay.Models
{
    public readonly struct RoundOutcome
    {
        public Reward? Reward { get; }
        public RoundResult Result => Reward.HasValue ? RoundResult.Won : RoundResult.Lost;

        public static RoundOutcome Loss => default;

        public RoundOutcome(Reward reward)
        {
            if (!reward.IsValid)
                throw new ArgumentException("A win requires a valid reward.", nameof(reward));

            Reward = reward;
        }
    }
}
