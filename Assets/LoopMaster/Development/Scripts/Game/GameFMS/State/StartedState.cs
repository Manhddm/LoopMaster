using Stateless;
using LoopMaster.Core.Domain;

namespace LoopMaster.Development.Scripts.Game.GameFMS.State
{
    public class StartedState : BaseGameState
    {
        public StartedState(GameStateMachine stateMachine, GameContext context, PuzzleSession session) : base(stateMachine, context)
        {
            stateMachine.Configure(GameState.Started)
                .OnEntry(() => session.IsPaused = false)
                .Permit(GameCommand.Pause, GameState.Paused)
                .Permit(GameCommand.Win, GameState.Won)
                .Permit(GameCommand.Lose, GameState.Lost)
                .Permit(GameCommand.Load, GameState.LoadingShown)
                .Permit(GameCommand.Exit, GameState.Ended);
        }
    }
}
