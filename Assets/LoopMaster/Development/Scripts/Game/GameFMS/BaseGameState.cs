
using LoopMaster.Development.Scripts.FMS;

namespace LoopMaster.Development.Scripts.Game.GameFMS
{
    public abstract class BaseGameState : State<GameState, GameCommand, GameContext>
    {
        protected BaseGameState(GameStateMachine stateMachine, GameContext context) : base(stateMachine, context)
        {
        }

    }
}
