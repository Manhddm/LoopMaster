using Stateless;

namespace LoopMaster.Development.Scripts.Game.GameFMS.State
{
    public class StartedState : BaseGameState
    {
        public StartedState(StateMachine<GameState, GameCommand> stateMachine, GameContext context) : base(stateMachine, context)
        {
        }
    }
}