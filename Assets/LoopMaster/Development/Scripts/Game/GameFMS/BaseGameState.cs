
using LoopMaster.Development.Scripts.FMS;
using Stateless;

namespace LoopMaster.Development.Scripts.Game.GameFMS
{
    public class BaseGameState : State<GameState, GameCommand, GameContext>
    {
        public BaseGameState(StateMachine<GameState, GameCommand> stateMachine, GameContext context) : base(stateMachine, context)
        {
        }
    }
}