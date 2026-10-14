using System;
using System.Threading;
using Core.Shared;
using Cysharp.Threading.Tasks;
using LoopMaster.Core.Data;
using LoopMaster.Core.Domain;
using LoopMaster.Development.Scripts.Command;
using LoopMaster.Development.Scripts.Game.GameFMS;
using LoopMaster.Scripts.Level;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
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
        private ICommandPublisher _publisher;
        private Camera _camera;
        private readonly CancellationTokenSource _lifetime = new();
        private bool _playTest, _disposed;

        [Inject]
        public void Construct(GameStateController controller, LevelDatabase levelDatabase,
            TransitionService transitionService, Camera camera, ICommandPublisher publisher)
        {
            _gameStateController = controller;
            _levelDatabase = levelDatabase;
            _transitionService = transitionService;
            _camera = camera;
            _publisher = publisher;
            if (!_playTest) ConfigureSharedCanvas();
        }

        public void ActiveBootLoader(bool isActive)
        {
            _playTest = isActive;
            if (audioListener != null) audioListener.enabled = isActive;
            if (eventSystem != null) eventSystem.gameObject.SetActive(isActive);
            if (canvas != null) canvas.gameObject.SetActive(isActive);
        }

        private void ConfigureSharedCanvas()
        {
            if (_transitionService != null)
            {
                var rootCanvas = _transitionService.RootCanvas;
                if (rootCanvas != null)
                {
                    rootCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                    rootCanvas.worldCamera = _camera;
                }
            }
        }

        public async UniTask StartLevelAsync(int selectedLevel, Action onBackToLobby, Action onRetry)
        {
            var levelMap = await _levelDatabase.GetLevelAsync(selectedLevel);
            _lifetime.Token.ThrowIfCancellationRequested();
            var context = _gameStateController.Context;
            context.CurrentLevel.Value = selectedLevel;
            context.CurrentLevelType.Value = levelMap.HardLevel switch
            {
                1 => LevelType.Hard,
                2 => LevelType.VeryHard,
                _ => LevelType.Normal
            };
            context.OnBackToLobby = onBackToLobby;
            context.OnRetry = onRetry;
            _gameStateController.LoadMap(levelMap);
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
            _gameStateController.Context.OnRetry = () => OnRetry();
        }

        private async UniTask OnRetry()
        {
            Time.timeScale = 1f;
            var loadSceneAsync = SceneManager.LoadSceneAsync("Gameplay", LoadSceneMode.Additive);
            await UniTask.WaitWhile(() => _transitionService.IsScreenInTransition);
            await SceneManager.UnloadSceneAsync("Gameplay");
            await UniTask.DelayFrame(1);
            await _publisher.PublishAsync(new SceneReadyCommand());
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
#if UNITY_EDITOR
        private void Update()
        {
            if (Keyboard.current.rKey.wasPressedThisFrame)
            {
                OnRetry();
            }
        }
#endif
    }
}
