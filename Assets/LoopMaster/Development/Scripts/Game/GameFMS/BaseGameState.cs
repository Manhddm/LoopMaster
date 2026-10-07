
using System.Threading;
using Cysharp.Threading.Tasks;
using LoopMaster.Development.Scripts.FMS;
using Stateless;
using VContainer.Unity;

namespace LoopMaster.Development.Scripts.Game.GameFMS
{
    public class BaseGameState : State<GameState, GameCommand, GameContext>, IAsyncStartable
    {
        public BaseGameState(StateMachine<GameState, GameCommand> stateMachine, GameContext context) : base(stateMachine, context)
        {
        }

        public UniTask StartAsync(CancellationToken cancellation = default)
        {
            return UniTask.CompletedTask;
        }
    }
}