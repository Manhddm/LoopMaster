using System;
using System.Threading;
using System.Threading.Tasks;
using Core.Domain.Commands;
using Core.Domain.Lobby.Home;
using Core.Presentation.Shared;
using Core.UseCase.Currency;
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
        [Inject] private TransitionService _transitionService;
        [Inject] private ICommandPublisher _publisher;
        // [Inject] private RemoteConfigUseCase _remoteConfigUseCase;
        [Inject] private LevelUseCase _levelUseCase;
        // [Inject] private AnalyticStatus _analyticStatus;
        // [Inject] private IHomeAnimationRepository _homeAnimationRepository;
        // [Inject] private PixelMapSuspendUseCase _suspendUseCase;
        // [Inject] private OfferUseCase _offerUseCase;
        // [Inject] private LevelProgressUseCase _levelProgressUseCase;
        [Inject] private CurrencyUseCase _currencyUseCase;
        // [Inject] private MigrationUseCase _migrationUseCase;
        private ReactiveCommand<int> _updateLevelCommand = new();
        
        private bool _busy = false;
        


        [Route]
        public async UniTask OnCommand(SceneReadyCommand command)
        {
            if (_busy) return;
            _busy = true;
            // await _homeAnimationRepository.InitializeAsync();
            // var homeAnimation = _homeAnimationRepository.Get();
            // await homeAnimation.InitializeAsync();
            var levelModel = await _levelUseCase.GetModel();
            var presenter = await _transitionService.ShowLobbyScreen(levelModel.CurrentLevel.Value);
            presenter.StartLevel.SubscribeAwait(LoadGameplayScene).AddTo(this);
            _updateLevelCommand.Subscribe(presenter.UpdateLevelText).AddTo(this);
        }
        [Route]
        private UniTask OnActiveLobbyScreenCommand(ActiveLobbyScreenCommand command)
        {
            _updateLevelCommand.Execute(command.Level);
            return UniTask.CompletedTask;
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
