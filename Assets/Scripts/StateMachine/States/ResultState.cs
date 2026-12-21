using System;
using TreasureHunt.Gameplay.Models;
using TreasureHunt.UI;

namespace TreasureHunt.StateMachine.States
{
    public sealed class ResultState : IState<RoundOutcome>
    {
        private readonly GameViewController _viewController;

        public event Action RestartRequested;

        public ResultState(GameViewController viewController)
        {
            _viewController = viewController;
        }

        public void Enter(RoundOutcome outcome)
        {
            _viewController.RestartClicked += OnRestartClicked;
            _viewController.ShowResult(outcome);
        }

        public void Exit() => _viewController.RestartClicked -= OnRestartClicked;

        private void OnRestartClicked() => RestartRequested?.Invoke();
    }
}
