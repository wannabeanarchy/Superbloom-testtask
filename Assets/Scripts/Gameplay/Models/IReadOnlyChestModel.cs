using System;

namespace TreasureHunt.Gameplay.Models
{
    public interface IReadOnlyChestModel
    {
        int Id { get; }
        ChestState State { get; }

        event Action<ChestState> StateChanged;
    }
}
