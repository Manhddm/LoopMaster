using LoopMaster.Development.Scripts.Game.Session;
using Cysharp.Threading.Tasks;
using LoopMaster.Core.Domain;
using UnityEngine;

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
            // Time.timeScale = 0.5f;
            Context.IsWon = false;
            Context.OnBackToLobby?.Invoke();
            return UniTask.CompletedTask;
        }
    }
}
