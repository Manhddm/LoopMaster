using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LoopMaster.Core.Data;
using LoopMaster.Core.Domain;
using LoopMaster.Development.Scripts.Command;
using LoopMaster.Development.Scripts.Game.GameFMS;
using LoopMaster.Development.Scripts.Game.Map;
using LoopMaster.Scripts.Level;
using R3;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using VContainer;
using VitalRouter;

namespace LoopMaster.Development.Scripts.Game
{
    [Routes]
    public partial class GameplayEntryPoint : MonoBehaviour
    {
        [SerializeField] private int level;
        [SerializeField] private EventSystem eventSystem;
        [SerializeField] private Canvas canvas;
        [SerializeField] private AudioListener audioListener;
        private LevelDatabase _levelDatabase;
        private GameStateController _gameStateController;
        private readonly CancellationTokenSource _lifetime = new();
        private DisposableBag _bag;
        private bool _playTest;
        private bool _isDisposed = false;
        
        [Inject]
        public void Construct(LevelDatabase levelDatabase, GameStateController gameStateController)
        {
            _levelDatabase = levelDatabase;
            _gameStateController = gameStateController;
        }

        public void ActiveBootLoader(bool isActive)
        {
            _playTest = isActive;
            audioListener.enabled = isActive;
            eventSystem.gameObject.SetActive(isActive);
            canvas.gameObject.SetActive(isActive);
        }
        [Route]
        private async UniTask On(SceneReadyCommand command)
        {
            if (_isDisposed) return;
            LevelGameData basicMap;
            if (_playTest)
            {
                basicMap = await _levelDatabase.GetLevelAsync(level);
                _gameStateController.LoadMap(basicMap);
            }
            else
            {
                // var model = await _levelUseCase.GetModel(GameMode.Campaign);
                // var playLevel = _levelProgressUseCase.SelectedLevel;
                // _gameStateController.Context.IsLevelReplay = model.CurrentLevel.Value > playLevel;
                // _gameStateController.Context.LevelSelected = playLevel;
                // _gameStateController.Context.LevelName = $"{playLevel}";
                // LevelType levelType;
                // (basicMap, levelType) = await _levelFactory.CreateAsync(playLevel);
                // _gameStateController.Context.LevelType = levelType;
            }
            // await UniTask.WaitUntil(() => _transitionService.IsInitialized);
            // _gameStateController.LoadMap(basicMap);
            // _gameStateController.Context.OnBackToLobby = () => OnBackToLobby();
            // _gameStateController.Context.OnRetry = () => OnRetry();

        }
        private async UniTask OnRetry()
        {
            // _suspendUseCase.ClearModel();
            // Time.timeScale = 1f;
            // var loadSceneAsync = SceneManager.LoadSceneAsync("Gameplay", LoadSceneMode.Additive);
            // var progress = new ProgressReactiveProperty();
            // var loadingTask = loadSceneAsync.ToUniTask(progress);
            // var presenter = await _transitionService.ShowLoadingScreen(progress);
            // await UniTask.WaitWhile(() => _transitionService.IsScreenInTransition);
            // await SceneManager.UnloadSceneAsync("Gameplay");
            // await UniTask.DelayFrame(1);
            // await UniTask.WhenAll(loadingTask, presenter.ShowLoadingTask());
            // await _publisher.PublishAsync(new SceneReadyCommand());
        }
        private void OnDestroy()
        {
            UnmapRoutes();
            Dispose();
        }
        public void Dispose()
        {
            _lifetime.Cancel();
            _lifetime.Dispose();
        }
    }
}
