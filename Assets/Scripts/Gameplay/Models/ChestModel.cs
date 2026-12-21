using System;

namespace TreasureHunt.Gameplay.Models
{
    internal sealed class ChestModel : IReadOnlyChestModel
    {
        public int Id { get; }
        public ChestState State { get; internal set; } = ChestState.Closed;

        public event Action<int, ChestState> StateChanged;

        internal ChestModel(int id)
        {
            Id = id;
        }

        internal void NotifyStateChanged()
        {
            StateChanged?.Invoke(Id, State);
        }
    }
}
