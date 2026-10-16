using Core.DI;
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
            InitializeGameStateMachineAndContext(builder);
            builder.UseEntryPoints(Lifetime.Scoped, entryPoints =>
            {
                entryPoints.Add<LoadingShowState>();
                entryPoints.Add<LoadedState>();
                entryPoints.Add<StartedState>();
                entryPoints.Add<PausedState>();
                entryPoints.Add<WonState>();
                entryPoints.Add<LostState>();
                entryPoints.Add<EndedState>();
                // entryPoints.Add<BoughtBoosterState>();
                // entryPoints.Add<ChoseBoosterState>();
                // entryPoints.Add<TutorialState>();
            });
            builder.Register<GameStateController>(Lifetime.Scoped);
        }

        private void InitializeGameStateMachineAndContext(IContainerBuilder builder)
        {
            var gameStateMachine = new GameStateMachine(GameState.LoadingShown);
            var gameContext = new GameContext();
            builder.RegisterInstance(gameStateMachine);
            builder.RegisterInstance(gameContext);
        }
    }
}
