using System;
using TreasureHunt.Gameplay.Models;
using TreasureHunt.StateMachine.States;

namespace TreasureHunt.StateMachine
{
    public sealed class GameStateMachine : IDisposable
    {
        private readonly IdleState _idleState;
        private readonly PlayingState _playingState;
        private readonly ResultState _resultState;
        private IExitableState _currentState;
        private bool _isDisposed;

        public GameStateMachine(IdleState idleState, PlayingState playingState, ResultState resultState)
        {
            _idleState = idleState;
            _playingState = playingState;
            _resultState = resultState;
        }

        public void Start()
        {
            if (_isDisposed)
                throw new ObjectDisposedException(nameof(GameStateMachine));
            if (_currentState != null)
                throw new InvalidOperationException("The state machine has already started.");

            _idleState.StartRequested += OnRoundRequested;
            _playingState.RoundFinished += OnRoundFinished;
            _resultState.RestartRequested += OnRoundRequested;

            ChangeState(_idleState);
        }

        private void OnRoundRequested() => ChangeState(_playingState);

        private void OnRoundFinished(RoundOutcome outcome) => ChangeState(_resultState, outcome);

        private void ChangeState(IState nextState)
        {
            _currentState?.Exit();
            _currentState = nextState;
            nextState.Enter();
        }

        private void ChangeState<T>(IState<T> nextState, T data)
        {
            _currentState?.Exit();
            _currentState = nextState;
            nextState.Enter(data);
        }

        public void Dispose()
        {
            if (_isDisposed)
                return;

            _isDisposed = true;
            _idleState.StartRequested -= OnRoundRequested;
            _playingState.RoundFinished -= OnRoundFinished;
            _resultState.RestartRequested -= OnRoundRequested;
            _currentState?.Exit();
            _currentState = null;
        }
    }
}
