using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LoopMaster.Core.Data;
using LoopMaster.Core.Domain;
using LoopMaster.Core.Shared;
using LoopMaster.Development.Scripts.Command;
using LoopMaster.Development.Scripts.Game.GameFMS;
using LoopMaster.Scripts.Level;
using UnityEngine;
using UnityEngine.EventSystems;
using VContainer;
using VitalRouter;

namespace LoopMaster.Development.Scripts.Game
{
    [Routes]
    public partial class GameplayEntryPoint : MonoBehaviour, IDisposable
    {
        [SerializeField] private int level = 1;
        [SerializeField] private EventSystem eventSystem;
        [SerializeField] private Canvas canvas;
        [SerializeField] private AudioListener audioListener;
        private GameStateController _gameStateController;
        private LevelDatabase _levelDatabase;
        private TransitionService _transitionService;
        private Camera _camera;
        private readonly CancellationTokenSource _lifetime = new();
        private bool _playTest, _disposed;

        [Inject]
        public void Construct(GameStateController controller,LevelDatabase levelDatabase, TransitionService transitionService, Camera camera)
        {
            _gameStateController = controller;
            _levelDatabase = levelDatabase;
            _transitionService = transitionService;
            _camera = camera;
        }

        public void ActiveBootLoader(bool isActive)
        {
            _playTest = isActive;
            if (audioListener != null) audioListener.enabled = isActive;
            if (eventSystem != null) eventSystem.gameObject.SetActive(isActive);
            if (canvas != null) canvas.gameObject.SetActive(isActive);
            if (!isActive)
            {
                var rootCanvas = _transitionService.RootCanvas;
                if (rootCanvas != null)
                {
                    rootCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                    rootCanvas.worldCamera = _camera;
                }
            }
        }

        [Route]
        private async UniTask On(SceneReadyCommand command)
        {
            if (_disposed) return;
            LevelGameData levelMap;
            Debug.Log($"Scene Ready + {_playTest}");
            if (_playTest)
            {
                levelMap = await _levelDatabase.GetLevelAsync(level);
                _gameStateController.Context.CurrentLevel.Value = level;
                var levelType = levelMap.HardLevel switch
                {
                    0 => LevelType.Normal,
                    1 => LevelType.Hard,
                    2 => LevelType.VeryHard
                };
                _gameStateController.Context.CurrentLevelType.Value = levelType;
                _gameStateController.LoadMap(levelMap);
            }
        }
        

        private void OnDestroy() => Dispose();
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            UnmapRoutes();
            _lifetime.Cancel();
            _lifetime.Dispose();
        }
    }
}
