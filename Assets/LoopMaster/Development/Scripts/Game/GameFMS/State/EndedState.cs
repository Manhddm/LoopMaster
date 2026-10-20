using LoopMaster.Development.Scripts.Game.Session;
using LoopMaster.Core.Domain;

namespace LoopMaster.Development.Scripts.Game.GameFMS.State
{
    public sealed class EndedState : BaseGameState
    {
        public EndedState(GameStateMachine stateMachine, GameContext context, PuzzleSession session) : base(stateMachine, context)
        {
            stateMachine.Configure(GameState.Ended)
                // .OnEntryFromAsync(Context.EndTrigger, OnEntry, "EndedState OnEntry")
                .Permit(GameCommand.Revive, GameState.Started)
                .Permit(GameCommand.Lose, GameState.Lost)
                .Permit(GameCommand.Win, GameState.Won);
        }
    }
}
