using LoopMaster.Development.Scripts.Game.GameFMS;
using LoopMaster.Development.Scripts.Game.GameFMS.State;
using Stateless;
using UnityEngine.Splines;
using VContainer;
using VContainer.Unity;

namespace LoopMaster.DI.ModuleInstaller
{
    public class GameInstaller : IModuleInstaller
    {
        public void Register(IContainerBuilder builder)
        {
            InitializeGameStateMachineAndContext(builder);
            builder.UseEntryPoints(Lifetime.Scoped, entryPoints =>
            {
                entryPoints.Add<LoadingShowState>();
                entryPoints.Add<LoadedState>();
                entryPoints.Add<StartedState>();
                // entryPoints.Add<PausedState>();
                // entryPoints.Add<WonState>();
                // entryPoints.Add<LostState>();
                // entryPoints.Add<EndedState>();
                // entryPoints.Add<BoughtBoosterState>();
                // entryPoints.Add<ChoseBoosterState>();
                // entryPoints.Add<TutorialState>();
            });
            builder.Register<GameStateController>(Lifetime.Scoped);
        }
        private void InitializeGameStateMachineAndContext(IContainerBuilder builder)
        {
            var gameStateMachine = new GameStateMachine(GameState.LoadingShown);
            var context = new GameContext
            {
                // ChooseBoosterTrigger = gameStateMachine.SetTriggerParameters<BoosterType>(GameCommand.ChooseBooster),
                // BuyBoosterTrigger = gameStateMachine.SetTriggerParameters<BoosterType>(GameCommand.BuyBooster),
                // ReviveTrigger = gameStateMachine.SetTriggerParameters<int>(GameCommand.Revive),
                // EndTrigger = gameStateMachine.SetTriggerParameters<EndGameType>(GameCommand.End),
                // TutorialTrigger = gameStateMachine.SetTriggerParameters<TutorialType>(GameCommand.Tutor),
            };
            builder.RegisterInstance(gameStateMachine)
                .AsSelf()
                .As<StateMachine<GameState, GameCommand>>();
            builder.RegisterInstance(context);
        }
    }
}
