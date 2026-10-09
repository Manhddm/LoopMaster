using LoopMaster.Development.Scripts.Game.GameFMS;
using LoopMaster.Development.Scripts.Game.GameFMS.State;
using Stateless;
using VContainer;
using VContainer.Unity;

namespace LoopMaster.DI.ModuleInstaller
{
    public sealed class GameInstaller : IModuleInstaller
    {
        public void Register(IContainerBuilder builder)
        {
            builder.RegisterInstance(new GameStateMachine(GameState.Ended, FiringMode.Queued))
                .AsSelf().As<StateMachine<GameState, GameCommand>>();
            builder.RegisterInstance(new GameContext());
            builder.Register<LoadingShowState>(Lifetime.Scoped);
            builder.Register<LoadedState>(Lifetime.Scoped);
            builder.Register<StartedState>(Lifetime.Scoped);
            builder.Register<PausedState>(Lifetime.Scoped);
            builder.Register<WonState>(Lifetime.Scoped);
            builder.Register<LostState>(Lifetime.Scoped);
            builder.Register<EndedState>(Lifetime.Scoped);
            builder.RegisterSelfAsEntryPoint<GameStateController>(Lifetime.Scoped);
        }
    }
}
