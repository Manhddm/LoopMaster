using System;
using Core.Presentation.Gameplay;
using Core.Presentation.Loading;
using Core.Presentation.Lobby;
using Core.Presentation.PauseGame;
using Core.Presentation.WinGame;
using Cysharp.Threading.Tasks;
using LoopMaster.Core.Domain;
using MXEngine.MXEngine.MVP;
using UnityEngine;
using UnityEngine.UI;
using VContainer;
using ZBase.UnityScreenNavigator.Core;
using ZBase.UnityScreenNavigator.Core.Activities;
using ZBase.UnityScreenNavigator.Core.Modals;
using ZBase.UnityScreenNavigator.Core.Screens;
using ZBase.UnityScreenNavigator.Core.Windows;

namespace Core.Shared
{
    public interface ICloseTransition
    {
        public UniTask ClosePopup();
    }

    public partial class TransitionService : ICloseTransition
    {
        private IObjectResolver _resolver;

        private ModalContainer _modalContainer;
        private ActivityContainer _activityContainer;
        private ActivityContainer _loadingContainer;
        private ScreenContainer _screenContainer;
        private Canvas _rootCanvas;
        public Canvas RootCanvas => _rootCanvas;
        public bool IsInitialized { get; private set; }
        public bool IsModalInTransition => _modalContainer.IsInTransition;
        public bool IsScreenInTransition => _screenContainer.IsInTransition;

        [Inject]
        public void Construct(IObjectResolver resolver)
        {
            _resolver = resolver;
        }

        public void FindContainer(IWindowContainerManager containerManager, Canvas rootCanvas)
        {
            _rootCanvas = rootCanvas;
            _modalContainer = containerManager.Find<ModalContainer>();
            _activityContainer = containerManager.Find<ActivityContainer>("ActivityContainer");
            _loadingContainer = containerManager.Find<ActivityContainer>("LoadingContainer");
            _screenContainer = containerManager.Find<ScreenContainer>();
            FixMask(_modalContainer, _activityContainer, _loadingContainer, _screenContainer);
            IsInitialized = true;
        }

        private void FixMask(params WindowContainerBase[] containerBases)
        {
            foreach (var containerBase in containerBases)
            {
                var mask2D = containerBase.GetComponent<RectMask2D>();
                mask2D.padding = Vector4.one * -1;
            }
        }

        public UniTask ClosePopup()
        {
            var modalsCount = _modalContainer.Modals.Count;
            return modalsCount > 0 ? _modalContainer.PopAsync(true) : UniTask.CompletedTask;
        }

        public void CloseAllPopup()
        {
            var modalsCount = _modalContainer.Modals.Count;
            for (var i = 0; i < modalsCount; i++)
            {
                _modalContainer.Pop(false);
            }
        }

        public UniTask<bool> BackToPreviousScreen(bool playAnimation = true)
        {
            return _screenContainer.Screens.Count > 1
                ? _screenContainer.PopAsync(playAnimation)
                    .ContinueWith(() => true)
                : UniTask.FromResult(false);
        }

        private UniTask<T> ShowScreenPresenterAsync<T, TView, TState>(string key, Func<TView, T> createFunc,
            bool isStack = true, bool isPooling = false, bool playAnimation = true)
            where T : ScreenPresenter<TView, TState>
            where TView : Screen<TState>
            where TState : ViewState, new()
        {
            var tcs = new UniTaskCompletionSource<T>();
            var options = new ScreenOptions(key,
                playAnimation,
                onLoaded: (view, args) =>
                {
                    var presenter = createFunc((TView)view);
                    _resolver.Inject(presenter);
                    presenter.Initialize();
                    tcs.TrySetResult(presenter);
                }, stack: isStack,
                poolingPolicy: isPooling ? PoolingPolicy.EnablePooling : PoolingPolicy.DisablePooling);
            _screenContainer.Push<TView>(options);
            return tcs.Task;
        }

        private UniTask<T> ShowModalPresenterAsync<T, TView, TState>(string key, Func<TView, T> createFunc,
            in float? backdropAlpha = null)
            where T : ModalPresenter<TView, TState>
            where TView : Modal<TState>
            where TState : ViewState, new()
        {
            var tcs = new UniTaskCompletionSource<T>();
            var options = new ModalOptions(key, onLoaded: (view, args) =>
            {
                var presenter = createFunc((TView)view);
                _resolver.Inject(presenter);
                presenter.Initialize();
                tcs.TrySetResult(presenter);
            }, backdropAlpha: backdropAlpha);
            _modalContainer.Push<TView>(options);
            return tcs.Task;
        }

        private UniTask<T> ShowActivityPresenterAsync<T, TView, TState>(string key, Func<TView, T> createFunc)
            where T : ActivityPresenter<TView, TState>
            where TView : Activity<TState>
            where TState : ViewState, new()
        {
            var tcs = new UniTaskCompletionSource<T>();
            var options = new ActivityOptions(key, onLoaded: (view, args) =>
            {
                var presenter = createFunc((TView)view);
                _resolver.Inject(presenter);
                presenter.Initialize();
                tcs.TrySetResult(presenter);
            });
            _activityContainer.Show<TView>(options);
            return tcs.Task;
        }

        // public async UniTask<GameplayPresenter> ShowCampaignScreen(string callLocation, int level, LevelType levelType)
        public async UniTask<GameplayPresenter> ShowCampaignScreen(int level, LevelType levelType, int capacity,
            int maxCapacity)
        {
            var presenter = await ShowScreenPresenterAsync<GameplayPresenter, GameplayScreen, GameplayScreenState>(
                "GameplayScreen",
                modal => new GameplayPresenter(modal, level, levelType, capacity, maxCapacity),
                isStack: false
            );
            return presenter;
        }

        public UniTask<LobbyPresenter> ShowLobbyScreen(int level)
        {
            var presenter = ShowScreenPresenterAsync<LobbyPresenter, LobbyScreen, LobbyViewState>(
                "LobbyScreen",
                modal => new LobbyPresenter(modal, level)
            );
            return presenter;
        }

        public async UniTask<PauseGamePresenter> ShowPauseGameModal()
        {
            var presenter = await ShowModalPresenterAsync<PauseGamePresenter, PauseGameModal, PauseGameState>(
                "PauseGameModal",
                modal => new PauseGamePresenter(modal)
            );
            return presenter;
        }

        public async UniTask<WinGamePresenter> ShowWinGameModal()
        {
            var presenter = await ShowModalPresenterAsync<WinGamePresenter, WinGameModal, WinGameState>(
                "WinGameModal",
                modal => new WinGamePresenter(modal), 0f
            );
            return presenter;
        }

        public async UniTask<LoadingPresenter> ShowLoadingScreen(ProgressReactiveProperty progress)
        {
            var presenter = await ShowScreenPresenterAsync<LoadingPresenter, LoadingScreen, LoadingViewState>(
                "LoadingScreen", screen => new LoadingPresenter(screen, progress), false, true);
            return presenter;
        }
    }
}