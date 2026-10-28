using System;
using System.Threading;
using Core.Domain.Commands;
using Core.Domain.Level;
using Core.Presentation.Shared;
using Core.UseCase.Level;
using Core.Utility;
using Cysharp.Threading.Tasks;
using LoopMaster.Core.Data;
using LoopMaster.Core.Domain;
using LoopMaster.Development.Scripts.Game.GameFMS;
using LoopMaster.Scripts.Level;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;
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
        [SerializeField] private Camera uiCamera;
        private GameStateController _gameStateController;
        private LevelDatabase _levelDatabase;
        private TransitionService _transitionService;
        private ICommandPublisher _publisher;
        private Camera _camera;
        private Camera _sharedUiCamera;
        private LevelUseCase _levelUseCase;
        private readonly CancellationTokenSource _lifetime = new();
        private bool _playTest, _disposed;

        [Inject]
        public void Construct(GameStateController controller, LevelDatabase levelDatabase, LevelUseCase levelUseCase,
            TransitionService transitionService, Camera camera, ICommandPublisher publisher)
        {
            _gameStateController = controller;
            _levelDatabase = levelDatabase;
            _levelUseCase = levelUseCase;
            _transitionService = transitionService;
            _camera = camera;
            _publisher = publisher;
            if (!_playTest) ConfigureSharedCanvas();
        }

        public void ActiveBootLoader(bool isActive)
        {
            _playTest = isActive;
            // Fail-Fast: 3 reference này là bắt buộc, thiếu trên Inspector thì nổ ngay tại đây.
            audioListener.enabled = isActive;
            eventSystem.gameObject.SetActive(isActive);
            canvas.gameObject.SetActive(isActive);
            uiCamera.gameObject.SetActive(isActive);
        }

        private void ConfigureSharedCanvas()
        {
            var rootCanvas = _transitionService.RootCanvas;
            // Optional: RootCanvas chỉ tồn tại sau TransitionService.FindContainer(), có thể chưa có lúc Construct.
            if (rootCanvas != null)
            {
                // Keep UI projection independent from the camera framing the map.
                _sharedUiCamera = rootCanvas.worldCamera;
                // Optional: canvas Screen Space - Overlay không có worldCamera nên không cần add vào stack.
                if (_sharedUiCamera != null)
                {
                    var stack = _camera.GetUniversalAdditionalCameraData().cameraStack;
                    // UICamera (HUD + ShuffleMask) phải vẽ TRƯỚC TopCamera: TopCamera đứng cuối
                    // stack để các khay Highlight (layer 6) nổi lên trên màn tối của ShuffleMask.
                    if (!stack.Contains(_sharedUiCamera)) stack.Insert(0, _sharedUiCamera);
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
            if (_playTest)
            {
                levelMap = await _levelDatabase.GetLevelAsync(level);
                _gameStateController.Context.CurrentLevel.Value = level;
                var levelType = levelMap.HardLevel switch
                {
                    0 => LevelType.Normal,
                    1 => LevelType.Hard,
                    2 => LevelType.VeryHard,
                    _ => throw new ArgumentOutOfRangeException()
                };
                _gameStateController.Context.CurrentLevelType.Value = levelType;
            }
            else
            {
                var model = await _levelUseCase.GetModel();
                levelMap = await _levelDatabase.GetLevelAsync(model.CurrentLevel.Value);
                var levelType = levelMap.HardLevel switch
                {
                    0 => LevelType.Normal,
                    1 => LevelType.Hard,
                    2 => LevelType.VeryHard,
                    _ => throw new ArgumentOutOfRangeException()
                };
                _gameStateController.Context.CurrentLevel.Value = model.CurrentLevel.Value;
                _gameStateController.Context.CurrentLevelType.Value = levelType;
            }

            await UniTask.WaitUntil(() => _transitionService.IsInitialized);
            _gameStateController.LoadMap(levelMap);
            _gameStateController.Context.OnBackToLobby = () => OnBackToLobby(_gameStateController.Context.IsWon);
            _gameStateController.Context.OnRetry = () => OnRetry();
        }

        private async UniTask OnBackToLobby(bool isWon)
        {
            Debug.Log($"GameplayEntryPoint OnBackToLobby IsWon : {isWon}");
            // _suspendUseCase.ClearModel();
            Time.timeScale = 1f;
            var progress = new ProgressReactiveProperty();
            var presenter = await _transitionService.ShowLoadingScreen(progress);
            await UniTask.WaitWhile(() => _transitionService.IsScreenInTransition);

            var unloadSceneAsync = SceneManager.UnloadSceneAsync("Gameplay");
            var loadingTask = unloadSceneAsync != null
                ? unloadSceneAsync.ToUniTask()
                : UniTask.CompletedTask;
            await UniTask.WhenAll(loadingTask, presenter.ShowLoadingTask());
            var levelModel = await _levelUseCase.GetModel();
            _publisher.Publish(
                new ActiveLobbyScreenCommand { Level = levelModel.CurrentLevel.Value, IsWonLevel = isWon });
            await _transitionService.BackToPreviousScreen(playAnimation: false);
            await _transitionService.HideLoadingScreen(playAnimation: true);
        }

        private async UniTask OnRetry()
        {
            Time.timeScale = 1f;
            var progress = new ProgressReactiveProperty();
            var presenter = await _transitionService.ShowLoadingScreen(progress);
            await UniTask.WaitWhile(() => _transitionService.IsScreenInTransition);
            var loadSceneAsync = SceneManager.LoadSceneAsync("Gameplay", LoadSceneMode.Additive);
            var loadingTask = loadSceneAsync != null
                ? loadSceneAsync.ToUniTask(progress)
                : UniTask.CompletedTask;
            await SceneManager.UnloadSceneAsync("Gameplay");
            await UniTask.DelayFrame(1);
            await UniTask.WhenAll(loadingTask, presenter.ShowLoadingTask());
            await _publisher.PublishAsync(new SceneReadyCommand());
        }


        private void OnDestroy() => Dispose();

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            // Guard vòng đời: camera có thể đã bị destroy trước entry point khi unload scene.
            if (_camera != null && _sharedUiCamera != null)
                _camera.GetUniversalAdditionalCameraData().cameraStack.Remove(_sharedUiCamera);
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