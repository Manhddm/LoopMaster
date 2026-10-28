using System;
using System.Collections.Generic;
using Core.APIGateway.Level;
using Core.Domain.Commands;
using Core.Domain.Currency;
using Core.Domain.Lobby.Home;
using Core.Presentation.Currency;
using Core.Presentation.Lobby.Home;
using Core.Presentation.Lobby.Shop;
using Core.Presentation.Shared;
using Core.UseCase.Level;
using Core.Utility;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.GUIComponents.TabGroup;
using MXEngine.MXEngine.MVP;
using R3;
using VContainer;
using VitalRouter;

namespace Core.Presentation.Lobby
{
    public class LobbyPresenter : ScreenPresenter<LobbyScreen, LobbyViewState>
    {
        private IHomeAnimationRepository _homeAnimationRepository;
        // private ShopItemUseCase _shopItemUseCase;
        private TransitionService _transitionService;
        // private OfferUseCase _offerUseCase;
        private DisposableBag _bag;
        private HomePresenter _homePresenter;
        // private LobbyShopPresenter _lobbyShopPresenter;
        // private LobbyShopPresenterFactory _lobbyShopPresenterFactory;
        private HomePresenterFactory _homePresenterFactory;
        private ICommandPublisher _publisher;
        // [Inject] private RemoteConfigUseCase _remoteConfigUseCase;
        [Inject] private LevelUseCase _levelUseCase;
        private float _startTime;
        private int _currentLevel;
        private ReactiveCommand<string> SwitchToShopCommand { get; } = new();
        private ReactiveCommand<string> SwitchToHomeCommand { get; } = new();
        public ReactiveCommand<Unit> StartLevel { get; } = new();

        public LobbyPresenter(LobbyScreen view, int currentLevel) : base(view)
        {
            _currentLevel = currentLevel;
        }

        [Inject]
        public void Construct(TransitionService transitionService, ICommandPublisher publisher,
            HomePresenterFactory homePresenterFactory, IHomeAnimationRepository homeAnimationRepository)
        {
            // _shopItemUseCase = shopItemUseCase;
            _transitionService = transitionService;
            // _offerUseCase = offerUseCase;
            // _lobbyShopPresenterFactory = lobbyShopPresenterFactory;
            _homeAnimationRepository = homeAnimationRepository;
            _homePresenterFactory = homePresenterFactory;
            _publisher = publisher;
        }

        protected override async UniTask Initialize(Memory<object> args, LobbyViewState state, LobbyScreen view)
        {
            state.HomeNavigatorViewState.IsSelected.Value = true;
            state.ShopNavigatorViewState.IsSelected.Value = false;
            state.ShopNavigatorViewState.SwitchCommand
                 .DelayFrame(1)
                 .SubscribeToCommand(SwitchToShopCommand).AddTo(ref _bag);
            state.HomeNavigatorViewState.SwitchCommand
                 .DelayFrame(1)
                 .SubscribeToCommand(SwitchToHomeCommand).AddTo(ref _bag);
            var sources = new List<TabGroup.TabSource>
            {
                new()
                {
                    IsInitial = state.ShopNavigatorViewState.IsSelected.Value,
                    SheetResourceKey = "ShopSheet",
                    SwitchTabCommand = SwitchToShopCommand.AsUnitObservable(),
                },
                new()
                {
                    IsInitial = state.HomeNavigatorViewState.IsSelected.Value,
                    SheetResourceKey = "HomeSheet",
                    SwitchTabCommand = SwitchToHomeCommand.AsUnitObservable(),
                }
            };

            SwitchToShopCommand
                .Where(_ => !view.LobbyTabGroup.IsInTransition)
                .Subscribe(location =>
                {
                    state.ShopNavigatorViewState.IsSelected.Value = true;
                    state.HomeNavigatorViewState.IsSelected.Value = false;
                    state.SelectCommand.Execute(view.ShopNavigatorView);
                    OnOpenShop(location);
                })
                .AddTo(ref _bag);

            SwitchToHomeCommand
                .Where(_ => !view.LobbyTabGroup.IsInTransition)
                .Subscribe(_ =>
                {
                    state.ShopNavigatorViewState.IsSelected.Value = false;
                    state.HomeNavigatorViewState.IsSelected.Value = true;
                    state.SelectCommand.Execute(view.HomeNavigatorView);
                })
                .AddTo(ref _bag);

            state.HomeNavigatorViewState.SwitchCommand
                 .Where(_ => !view.LobbyTabGroup.IsInTransition)
                 .Subscribe(_ => { OnCloseShop(); })
                 .AddTo(ref _bag);

            view.LobbyTabGroup.OnTabLoaded
                .Subscribe(state, onNext: OnTabLoaded)
                .AddTo(ref _bag);

            view.HomeNavigatorView.InitializeAsync(state.HomeNavigatorViewState).Forget();
            view.ShopNavigatorView.InitializeAsync(state.ShopNavigatorViewState).Forget();
            //view.LobbyTabGroup.InitializeAsync(sources).Forget();
            _homeAnimationRepository.InitializeAsync()
                                    .ContinueWith(() => view.LobbyTabGroup.InitializeAsync(sources));

            // var shopItemModel = await _shopItemUseCase.GetShopModel();
            // shopItemModel.NoAdsBought
            //              .Select(CheckPlaceHolder)
            //              .SubscribeToReactiveProperty(state.EnableAdHolder)
            //              .AddTo(ref _bag);

            _publisher.PublishAsync(new AskPermissionNotificationCommand());
        }

        // private bool CheckPlaceHolder(bool isBought)
        // {
        //     if (!_remoteConfigUseCase.CanShowBanner)
        //         return false;
        //     if (!_remoteConfigUseCase.CanShowBannerLobby)
        //         return false;
        //     return !isBought;
        // }

        private void OnOpenShop(string location)
        {
            // _startTime = UnityEngine.Time.time;
            // _publisher.PublishAsync(new OpenShopCommand
            // {
            //     ShopId = "lobby_shop",
            //     EntryPoint = location
            // });
        }

        private void OnCloseShop()
        {
            // _publisher.PublishAsync(new CloseShopCommand
            // {
            //     ShopId = "lobby_shop",
            //     Reason = "navigation_back_to_home",
            //     Duration = TimeSpan.FromSeconds(UnityEngine.Time.time - _startTime)
            // });
        }

        /*
        private async UniTask CheckOffer()
        {
            var levelModel = await _levelUseCase.GetModel(GameMode.Campaign);
            var isLevelIgnoreLobby = await _remoteConfigUseCase.IsLevelIgnoreLobby(levelModel.CurrentLevel.Value);
            if (isLevelIgnoreLobby)
                return;

            var showOffer = await _offerUseCase.ShowOffer();
            await UniTask.Delay(250);
            switch (showOffer)
            {
                case OfferType.DailyReward:
                    _transitionService.ShowDailyGiftModal("lobby_auto_offer").Forget();
                    break;
                case OfferType.LuckyWheel:
                    _transitionService.ShowLuckySpinModal("lobby_auto_offer").Forget();
                    break;
                case OfferType.StarterPack:
                    _transitionService.ShowStarterPackModal("lobby_auto_offer").Forget();
                    break;
                case OfferType.NoAds:
                    _transitionService.ShowNoAdsPackModal("lobby_auto_offer").Forget();
                    break;
                case OfferType.BuyEnergy:
                    var presenter = await _transitionService.ShowBuyEnergyModal(false, "lobby_auto_offer");
                    presenter.AddMoreGoldCommand
                             .Subscribe(_ =>
                             {
                                 _transitionService.CloseAllPopup();
                                 SwitchToShopCommand.Execute("lobby_auto_offer");
                                 _lobbyShopPresenter.SnapToGoldContent();
                             })
                             .AddTo(ref _bag);
                    break;
                case OfferType.DailyMilestone:
                    _transitionService.ShowDailyModal("lobby_screen").Forget();
                    break;
                case OfferType.NoAdsWarning:
                    _transitionService.ShowNoAdsWarningModal("lobby_screen").Forget();
                    break;
                case OfferType.RateUs:
                    _transitionService.ShowRateUsModal("lobby_auto_offer").Forget();
                    break;
            }
        }
        */

        public void UpdateLevelText(int level)
        {
            _homePresenter.UpdateLevelText(level);
        }

        private void OnTabLoaded(TabGroup.TabLoadedEvent tabLoadedEvent, LobbyViewState state)
        {
            switch (tabLoadedEvent.Sheet)
            {
                case HomeSheet homeSheet:
                    InitializeHomeSheet(homeSheet, state);
                    break;
                case ShopSheet shopSheet:
                    InitializeShopSheet(shopSheet);
                    break;
            }
        }

        private void InitializeHomeSheet(HomeSheet homeSheet, LobbyViewState state)
        {
            var homeAnimation = _homeAnimationRepository.Get();
            _homePresenter = _homePresenterFactory.Create(homeSheet, homeAnimation);
            _homePresenter.AddGoldCommand
                          .SubscribeToCommand(state.ShopNavigatorViewState.SwitchCommand)
                          .AddTo(ref _bag);
            // _homePresenter.AddGoldCommand
            //               .Subscribe(_ => _lobbyShopPresenter.SnapToGoldContent())
            //               .AddTo(ref _bag);
            _homePresenter.Initialize();
            _homePresenter.StartLevel.SubscribeToCommand(StartLevel)
                          .AddTo(ref _bag);
            UpdateLevelText(_currentLevel);
        }

        private void InitializeShopSheet(ShopSheet shopSheet)
        {
            // _lobbyShopPresenter = _lobbyShopPresenterFactory.Create(shopSheet, "lobby_shop");
            // _lobbyShopPresenter.Initialize();
        }

        protected override UniTask WillPopEnter(Memory<object> args, LobbyViewState state, LobbyScreen view)
        {
            //var homeAnimation = _homeAnimationRepository.Get();
            //homeAnimation.SetActive(true);
            // _publisher.PublishAsync(new ShowBannerCommand(_remoteConfigUseCase.CanShowBannerLobby, view.Identifier));
            _homePresenter.PlayEnterCommand.Execute(Unit.Default);
            SwitchToHomeCommand.Execute("lobby_screen");
            return UniTask.CompletedTask;
        }

        protected override void DidPushEnter(Memory<object> args, LobbyViewState state, LobbyScreen view)
        {
            // CheckOffer().Forget();
            //AudioManager.PlayMusic(MusicType._BGM2, true);
        }

        protected override UniTask DidPopEnter(Memory<object> args, LobbyViewState state, LobbyScreen view)
        {
            // CheckOffer().Forget();
            // AudioManager.PlayMusic(MusicType._BGM2, true);
            return UniTask.CompletedTask;
        }

        protected override void DidPushExit(Memory<object> args, LobbyViewState state, LobbyScreen view)
        {
            var homeAnimation = _homeAnimationRepository.Get();
            if (homeAnimation != null)
            {
                homeAnimation.SetActive(false);
            }
        }


        protected override void Dispose(LobbyViewState state, LobbyScreen view)
        {
            _bag.Dispose();
        }
    }
}
