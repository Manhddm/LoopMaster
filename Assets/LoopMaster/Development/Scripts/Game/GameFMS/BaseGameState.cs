
using System.Threading;
using Cysharp.Threading.Tasks;
using LoopMaster.Development.Scripts.FMS;
using VContainer.Unity;

namespace LoopMaster.Development.Scripts.Game.GameFMS
{
    public abstract class BaseGameState : State<GameState, GameCommand, GameContext>, IAsyncStartable
    {
        protected BaseGameState(GameStateMachine stateMachine, GameContext context) : base(stateMachine, context)
        {
        }

        public UniTask StartAsync(CancellationToken cancellation = default)
        {
            return UniTask.CompletedTask;
        }
    }
}
