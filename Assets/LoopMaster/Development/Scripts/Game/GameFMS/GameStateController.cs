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
            Debug.Log($"create state machine");
            _stateMachine = stateMachine;
            _gameContext = gameContext;
        }

        // public void LoadMap(GameMap map)
        // {
        //     _stateMachine.OnUnhandledTrigger((state, command) =>
        //     {
        //         Debug.LogError($"Unhandled command {command} in state {state}");
        //     });
        //     _stateMachine.OnTransitioned(transition =>
        //     {
        //         Debug.Log($"{transition.Source} + {transition.Trigger} => {transition.Destination}");
        //     });
        //     map.Initialize();
        //     Context.GameMap = map;
        //     _stateMachine.Activate();
        // }
    }
}