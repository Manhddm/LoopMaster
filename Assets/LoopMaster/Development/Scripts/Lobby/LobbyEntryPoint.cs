using System;
using System.Threading;
using System.Threading.Tasks;
using Core.Domain.Commands;
using Core.Shared;
using Core.UseCase.Level;
using Core.Utility;
using Cysharp.Threading.Tasks;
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
            var presenter = await _transitionService.ShowLobbyScreen();
            presenter.Play.SubscribeAwait(LoadGameplayScene).AddTo(this); 
        }

        private async ValueTask LoadGameplayScene(Unit arg1, CancellationToken token)
        {
            var progress = new ProgressReactiveProperty();
            var presenter = await _transitionService.ShowLoadingScreen(progress);
            var loadSceneAsync = SceneManager.LoadSceneAsync("Gameplay", LoadSceneMode.Additive);
            var loadingTask = loadSceneAsync != null
                ? loadSceneAsync.ToUniTask(progress, cancellationToken: token)
                : UniTask.CompletedTask;
            await UniTask.WhenAll(loadingTask, presenter.ShowLoadingTask());
            await _publisher.PublishAsync(new SceneReadyCommand(), token);
        }
        
    }
}
