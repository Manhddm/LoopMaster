using LoopMaster.Core.Domain;
using UnityEngine;

namespace LoopMaster.Development.Scripts.Game.GameFMS.State
{
    public sealed class WonState : BaseGameState
    {
        public WonState(GameStateMachine machine, GameContext context, PuzzleSession session) : base(machine, context)
        {
            machine.Configure(GameState.Won).OnEntry(() =>
                {
                    session.IsPaused = true;
                    OnEntry();
                })
                .Permit(GameCommand.Load, GameState.LoadingShown).Permit(GameCommand.Exit, GameState.Ended);
        }

        private void OnEntry()
        {
            Debug.Log("Entering Won state");
        }
    }
}
