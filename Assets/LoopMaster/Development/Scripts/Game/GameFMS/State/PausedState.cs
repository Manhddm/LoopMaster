using Cysharp.Threading.Tasks;
using LoopMaster.Core.Domain;

namespace LoopMaster.Development.Scripts.Game.GameFMS.State
{
    public sealed class PausedState : BaseGameState
    {
        private GameState _sourceState;
        public PausedState(GameStateMachine stateMachine, GameContext context, PuzzleSession session) : base(stateMachine, context)
        {
            stateMachine.Configure(GameState.Paused)
                .OnEntry(transition => OnEntry(transition).Forget())
                .OnExit(OnExit)
                .PermitDynamic(GameCommand.Resume, SourceStateSelector);
        }
        private GameState SourceStateSelector()
        {
            return _sourceState;
        }
        private async UniTask OnEntry(GameStateMachine.Transition transition)
        {
            _sourceState = transition.Source;
        }

        private void OnExit()
        {
            
        }
    }
}
