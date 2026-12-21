using System;
using System.Collections.Generic;

namespace TreasureHunt.Gameplay.Models
{
    public interface IReadOnlyRoundModel
    {
        IReadOnlyList<IReadOnlyChestModel> Chests { get; }
        int RemainingAttempts { get; }

        event Action<int> AttemptsChanged;
    }
}
