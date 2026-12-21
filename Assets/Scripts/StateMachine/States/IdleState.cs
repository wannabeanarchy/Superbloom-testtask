using System;
using TreasureHunt.UI;

namespace TreasureHunt.StateMachine.States
{
    public sealed class IdleState : IState
    {
        private readonly GamePresenter _presenter;

        public event Action StartRequested;

        public IdleState(GamePresenter presenter)
        {
            _presenter = presenter;
        }

        public void Enter()
        {
            _presenter.StartClicked += OnStartClicked;
            _presenter.ShowStart();
        }

        public void Exit() => _presenter.StartClicked -= OnStartClicked;

        private void OnStartClicked() => StartRequested?.Invoke();
    }
}
