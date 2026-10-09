using LoopMaster.Core.Domain;

namespace LoopMaster.Development.Scripts.Game.GameFMS.State
{
    public sealed class PausedState : BaseGameState
    {
        public PausedState(GameStateMachine machine, GameContext context, PuzzleSession session) : base(machine, context)
        {
            machine.Configure(GameState.Paused).OnEntry(() => session.IsPaused = true)
                .Permit(GameCommand.Resume, GameState.Started)
                .Permit(GameCommand.Load, GameState.LoadingShown).Permit(GameCommand.Exit, GameState.Ended);
        }
    }
}
