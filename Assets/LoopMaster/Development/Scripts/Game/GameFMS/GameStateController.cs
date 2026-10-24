using LoopMaster.Core.Data;
using UnityEngine;

namespace LoopMaster.Development.Scripts.Game.GameFMS
{
    public class GameStateController
    {
        private readonly GameStateMachine _stateMachine;
        private readonly GameContext _gameContext;
        public GameContext Context => _gameContext;
        public GameStateController(GameStateMachine stateMachine, GameContext gameContext)
        {
            _stateMachine = stateMachine;
            _gameContext = gameContext;
        }

        public void LoadMap(LevelGameData map)
        {
            _stateMachine.OnUnhandledTrigger((state, command) =>
            {
                Debug.LogError($"Unhandled command {command} in state {state}");
            });
            // map.Initialize();
            Context.LevelGameData = map;
            _stateMachine.Activate();
        }
    }
}