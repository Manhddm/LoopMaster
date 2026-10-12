using Cysharp.Threading.Tasks;
using LoopMaster.Core.Domain;

namespace LoopMaster.Development.Scripts.Game.GameFMS.State
{
    public sealed class LostState : BaseGameState
    {
        public LostState(GameStateMachine stateMachine, GameContext context, PuzzleSession session) : base(stateMachine, context)
        {
            stateMachine.Configure(GameState.Lost)
                .OnEntryAsync(OnEntry, "LostState OnEntry");
        }

        private UniTask OnEntry()
        {
            return UniTask.CompletedTask;
        }
    }
}
