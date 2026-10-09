using LoopMaster.Core.Domain;

namespace LoopMaster.Development.Scripts.Game.GameFMS.State
{
    public sealed class EndedState : BaseGameState
    {
        public EndedState(GameStateMachine machine, GameContext context, PuzzleSession session) : base(machine, context)
        {
            machine.Configure(GameState.Ended).OnEntry(() => session.IsPaused = true)
                .Permit(GameCommand.Load, GameState.LoadingShown).Ignore(GameCommand.Exit);
        }
    }
}
