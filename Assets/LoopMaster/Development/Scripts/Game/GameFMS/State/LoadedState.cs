using Stateless;

namespace LoopMaster.Development.Scripts.Game.GameFMS.State
{
    public class LoadedState : BaseGameState
    {
        public LoadedState(StateMachine<GameState, GameCommand> stateMachine, GameContext context) : base(stateMachine, context)
        {
        }
    }
}