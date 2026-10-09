using Stateless;

namespace LoopMaster.Development.Scripts.Game.GameFMS.State
{
    public class LoadedState : BaseGameState
    {
        public LoadedState(GameStateMachine stateMachine, GameContext context) : base(stateMachine, context)
        {
            stateMachine.Configure(GameState.Loaded)
                .Permit(GameCommand.Start, GameState.Started)
                .Permit(GameCommand.Load, GameState.LoadingShown)
                .Permit(GameCommand.Exit, GameState.Ended);
        }
    }
}
