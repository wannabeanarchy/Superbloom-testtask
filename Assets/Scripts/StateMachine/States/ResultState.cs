using System;
using TreasureHunt.Gameplay.Models;
using TreasureHunt.UI;

namespace TreasureHunt.StateMachine.States
{
    public sealed class ResultState : IState<RoundOutcome>
    {
        private readonly GamePresenter _presenter;

        public event Action RestartRequested;

        public ResultState(GamePresenter presenter)
        {
            _presenter = presenter;
        }

        public void Enter(RoundOutcome outcome)
        {
            _presenter.RestartClicked += OnRestartClicked;
            _presenter.ShowResult(outcome);
        }

        public void Exit() => _presenter.RestartClicked -= OnRestartClicked;

        private void OnRestartClicked() => RestartRequested?.Invoke();
    }
}
