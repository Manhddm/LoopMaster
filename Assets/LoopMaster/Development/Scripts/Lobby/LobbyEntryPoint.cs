using System;
using System.Threading;
using System.Threading.Tasks;
using Core.Shared;
using Core.UseCase.Level;
using Cysharp.Threading.Tasks;
using LoopMaster.Development.Scripts.Command;
using LoopMaster.Development.Scripts.Game;
using R3;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;
using VitalRouter;

namespace LoopMaster.Development.Scripts.Lobby
{
    [Routes]
    public partial class LobbyEntryPoint : MonoBehaviour
    {
        [SerializeField] private Camera lobbyCamera;
        [SerializeField] private Camera uiCamera;
        [SerializeField] private Canvas canvas;
        [Inject] private TransitionService _transitionService;
        [Inject] private LevelUseCase _levelUseCase;
        [Inject] private ICommandPublisher _publisher;
        
        private DisposableBag _subscriptions;
        private bool _busy = false;

        private void OnEnable()
        {
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        private void OnDisable() => SceneManager.sceneUnloaded -= OnSceneUnloaded;

        private void OnSceneUnloaded(Scene scene)
        {
            if (scene.name == "Gameplay") lobbyCamera.enabled = true;
        }


        [Route]
        public async UniTask OnCommand(SceneReadyCommand command)
        {
            if (_busy) return;
            _busy = true;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = uiCamera;
            var levelModel = await _levelUseCase.GetModel();
            var presenter = await _transitionService.ShowLobbyScreen(levelModel.CurrentLevel.Value);
            presenter.Play.SubscribeAwait(LoadGameplayScene).AddTo(this);
        }

        private async ValueTask LoadGameplayScene(Unit arg1, CancellationToken token)
        {
            var loadSceneAsync = SceneManager.LoadSceneAsync("Gameplay", LoadSceneMode.Additive);
            var progress = new ProgressReactiveProperty();
            var loadingTask = loadSceneAsync.ToUniTask(progress);
            var presenter = await _transitionService.ShowLoadingScreen(progress);
            await UniTask.WaitWhile(() => _transitionService.IsScreenInTransition);
            await UniTask.WhenAll(loadingTask, presenter.ShowLoadingTask());
            await _publisher.PublishAsync(new SceneReadyCommand() , token);
        }
        
    }
}
