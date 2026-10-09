using LoopMaster.Core.Domain;

namespace LoopMaster.Development.Scripts.Game.GameFMS.State
{
    public sealed class LostState : BaseGameState
    {
        public LostState(GameStateMachine machine, GameContext context, PuzzleSession session) : base(machine, context)
        {
            machine.Configure(GameState.Lost).OnEntry(() => session.IsPaused = true)
                .Permit(GameCommand.Load, GameState.LoadingShown).Permit(GameCommand.Exit, GameState.Ended);
        }
    }
}
