using Stateless;

namespace LoopMaster.Development.Scripts.Game.GameFMS
{
    public class GameStateMachine : StateMachine<GameState, GameCommand>
    {
        public GameStateMachine(GameState initialState) : base(initialState)
        {
        }

        public GameStateMachine(GameState initialState, FiringMode firingMode) : base(initialState, firingMode)
        {
        }
    }
}