using Cysharp.Threading.Tasks;
using TreasureHunt.Bootstrap;
using TreasureHunt.Configs;
using TreasureHunt.Gameplay;
using TreasureHunt.Rewards;
using TreasureHunt.StateMachine;
using TreasureHunt.StateMachine.States;
using TreasureHunt.UI;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace TreasureHunt.DI
{
    public sealed class GameLifetimeScope : LifetimeScope
    {
        [SerializeField] private GameConfigAsset _gameConfig;
        [SerializeField] private GameView _gameView;

        protected override void Configure(IContainerBuilder builder)
        {
            RegisterConfiguration(builder);
            RegisterGameplay(builder);
            RegisterUI(builder);
            RegisterStateMachine(builder);
            builder.RegisterEntryPoint<GameBootstrap>();
        }

        private void RegisterConfiguration(IContainerBuilder builder)
        {
            builder.Register<LocalGameConfigProvider>(Lifetime.Singleton)
                .As<IGameConfigProvider>()
                .WithParameter(_gameConfig);
            builder.Register<GameConfigStorage>(Lifetime.Singleton).AsSelf().As<IGameConfigStorage>();
        }

        private static void RegisterGameplay(IContainerBuilder builder)
        {
            builder.RegisterInstance(new System.Random());
            builder.RegisterInstance<AsyncDelay>(
                (duration, token) => UniTask.Delay(duration, cancellationToken: token));
            builder.Register<RewardGenerator>(Lifetime.Singleton);
            builder.Register<RoundFactory>(Lifetime.Singleton);
            builder.Register<Wallet>(Lifetime.Singleton).AsSelf().As<IReadOnlyWallet>();
        }

        private void RegisterUI(IContainerBuilder builder)
        {
            builder.RegisterComponent(_gameView).As<IGameView>();
            builder.Register<GamePresenter>(Lifetime.Singleton);
        }

        private static void RegisterStateMachine(IContainerBuilder builder)
        {
            builder.Register<IdleState>(Lifetime.Singleton);
            builder.Register<PlayingState>(Lifetime.Singleton);
            builder.Register<ResultState>(Lifetime.Singleton);
            builder.Register<GameStateMachine>(Lifetime.Singleton);
        }
    }
}
