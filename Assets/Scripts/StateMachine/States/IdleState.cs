using System;
using TreasureHunt.UI;

namespace TreasureHunt.StateMachine.States
{
    public sealed class IdleState : IState
    {
        private readonly GameViewController _viewController;

        public event Action StartRequested;

        public IdleState(GameViewController viewController)
        {
            _viewController = viewController;
        }

        public void Enter()
        {
            _viewController.StartClicked += OnStartClicked;
            _viewController.ShowStart();
        }

        public void Exit() => _viewController.StartClicked -= OnStartClicked;

        private void OnStartClicked() => StartRequested?.Invoke();
    }
}
