using LoopMaster.Core.Domain;

namespace LoopMaster.Development.Scripts.Game.GameFMS.State
{
    public sealed class LoadingShowState : BaseGameState
    {
        public LoadingShowState(GameStateMachine machine, GameContext context, PuzzleSession session) : base(machine, context)
        {
            machine.Configure(GameState.LoadingShown).OnEntry(() => session.IsPaused = true)
                .Permit(GameCommand.WaitForInput, GameState.Loaded)
                .Permit(GameCommand.LoadFailed, GameState.Ended).Permit(GameCommand.Exit, GameState.Ended);
        }
    }
}
