using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Core.Domain.Booster;
using Core.Domain.Commands;
using Core.Domain.Currency;
using Core.Domain.Energy;
using Core.Domain.Level;
using Core.Domain.Lobby.Home;
using Core.Presentation.Currency;
using Core.Presentation.Energy;
using Core.Presentation.Shared;
using Core.UseCase.Energy;
using Core.UseCase.Level;
using Core.Utility;
using R3;
using UnityEngine;
using VContainer;
using MXEngine.MXEngine.MVP;
using VitalRouter;

namespace Core.Presentation.Lobby.Home
{
    [Routes]
    public partial class HomePresenter : SheetPresenter<HomeSheet, HomeViewState>
    {
        private LevelUseCase _levelUseCase;
        private IHomeAnimation _homeAnimation;
        private TransitionService _transitionService;
        // private ILiveOpRepository _liveOpRepository;
        // private ShopItemUseCase _shopItemUseCase;
        private EnergyUseCase _energyUseCase;
        // private ProfileUseCase _profileUseCase;
        // private IAvatarRepository _avatarRepository;
        // private IFrameRepository _frameRepository;
        private CurrencyPresenterFactory _currencyPresenterFactory;
        private DisposableBag _bag;
        private EnergyModel _energyModel;
        private HomeSheet _homeSheet;
        private ICommandSubscribable _commandSubscribable;
        // private ProfilePresenter _profilePresenter;
        // [Inject] private RemoteConfigUseCase _remoteConfigUseCase;
        // [Inject] private LevelProgressUseCase _levelProgressUseCase;
        //[Inject] private DailyTasksUseCase _dailyTasksUseCase;
        //[Inject] private IDailyTasksDatabase _dailyTasksDatabase;
        // [Inject] private IDailyRewardsDatabase _dailyRewardsDatabase;

        // private DailyRewardsUseCase _dailyRewardsUseCase;
        public ReactiveCommand<Unit> StartLevel { get; } = new();
        
        public ReactiveCommand PlayEnterCommand { get; } = new();
        public ReactiveCommand<string> AddGoldCommand { get; } = new();
        private ReactiveCommand<MachineAnimationState> _backLobbyCommand { get; } = new();

        // private List<LiveOpType> _leftLiveOpTypes = new()
        //     { LiveOpType.StarterPack};

        // private List<LiveOpType> _rightLiveOpTypes = new()
        // {
        //     LiveOpType.NoAds
        // };

        private EnergyPresenterFactory _energyPresenterFactory;
        // private ILevelDataFactory _levelDataFactory;
        // private Dictionary<LiveOpType, LiveOpEntryPresenter> liveOpEntryPresenterDict = new();
        private CancellationTokenSource _tickCts;
        private bool _isLeft;

        public HomePresenter(HomeSheet view, IHomeAnimation homeAnimation) : base(view)
        {
            _homeAnimation = homeAnimation;
        }

        [Inject]
        public void Construct(EnergyUseCase energyUseCase, LevelUseCase levelUseCase,
            TransitionService transitionService,
            CurrencyPresenterFactory currencyPresenterFactory, EnergyPresenterFactory energyPresenterFactory,
            ICommandSubscribable commandSubscribable)
        {
            // _shopItemUseCase = shopItemUseCase;
            _energyUseCase = energyUseCase;
            _levelUseCase = levelUseCase;
            // _liveOpRepository = liveOpRepository;
            _transitionService = transitionService;
            // _profileUseCase = profileUseCase;
            // _avatarRepository = avatarRepository;
            // _frameRepository = frameRepository;
            _currencyPresenterFactory = currencyPresenterFactory;
            _energyPresenterFactory = energyPresenterFactory;
            _commandSubscribable = commandSubscribable;
            // _levelDataFactory = levelDataFactory;
        }

        protected override async UniTask Initialize(HomeViewState state, HomeSheet view)
        {
            MapTo(_commandSubscribable);
            await InitializeLiveOp(view);
            _homeSheet = view;
            _energyModel = await _energyUseCase.GetEnergyModel();
            _energyModel.InfiniteCountDown.Subscribe(view.InfiniteEnergyTimer.UpdateTimer).AddTo(ref _bag);
            var levelModel = await _levelUseCase.GetModel();
            var goldPresenter = _currencyPresenterFactory.Create(View.GoldView, CurrencyType.Gold, OnClickedAddGold);
            goldPresenter.Initialize();
            goldPresenter.AddTo(ref _bag);

            var energyPresenter = _energyPresenterFactory.Create(view.EnergyView, () => ShowAddMoreEnergy());
            energyPresenter.Initialize();
            energyPresenter.AddTo(ref _bag);

            // var starPresenter = _currencyPresenterFactory.Create(View.StarView, CurrencyType.Star);
            // starPresenter.Initialize();
            // starPresenter.AddTo(ref _bag);

            //await SetLobbyProfile(view);

            levelModel.CurrentLevel.SubscribeToReactiveProperty(state.Level);
            // levelModel.CurrentLevel
            //           .Select(level => _levelDataFactory.Create(level).LevelType)
            //           .SubscribeToReactiveProperty(state.LevelType)
            //           .AddTo(ref _bag);
            // state.SelectedLevel
            //      .Select(level => _levelDataFactory.Create(level).LevelType)
            //      .SubscribeToReactiveProperty(state.LevelType)
            //      .AddTo(ref _bag);

            // levelModel.CurrentLevel
            //           .SubscribeAwait(async (currentLevel, token) =>
            //           {
            //               var mapCellDatas = await CreateLevelCellsWithStars(currentLevel);
            //               if (token.IsCancellationRequested)
            //                   return;
            //
            //               state.MapCellDatas.Value = mapCellDatas;
            //           })
            //           .AddTo(ref _bag);
            state.SettingCommand
                 .Subscribe(onNext: OnClickedSettingButton)
                 .AddTo(ref _bag);
            state.PlayCommand
                 .Subscribe(_ => OnLeave(state.LeaveCommand).Forget())
                 .AddTo(ref _bag);
            _backLobbyCommand.SubscribeToCommand(state.BackToLobbyCommand).AddTo(ref _bag);

            // state.ShowProfileCommand.Subscribe(_ => ShowProfile().Forget()).AddTo(ref _bag);

            //_levelDataFactory.CreateLevelCells(levelModel.CurrentLevel)
            _bag.AddTo(view);

            PlayEnterCommand.Subscribe(onNext: _ =>
                                OnEnter(state.ResetCommand, state.EnterCommand, state).Forget())
                            .AddTo(ref _bag);
            await UniTask.DelayFrame(1);
            PlayEnterCommand.Execute(Unit.Default);
        }
        

        // private int ResolveSelectedLevel(int savedLevel, int currentLevel)
        // {
        //     return savedLevel > 0 && savedLevel <= currentLevel ? savedLevel : currentLevel;
        // }
        [Route]
        private async UniTask OnActiveLobbyScreenCommand(ActiveLobbyScreenCommand command)
        {
            // _updateLevelCommand.Execute(command.Level);
            var state = command.IsWonLevel switch
            {
                true => MachineAnimationState.Enter,
                _ => MachineAnimationState.Idle
            };
            await UniTask.WaitWhile(() => _transitionService.IsScreenInTransition, cancellationToken: View.GetCancellationTokenOnDestroy());
            _backLobbyCommand.Execute(state);
            UpdateLevelText(command.Level);
        }

        public void UpdateLevelText(int level)
        {
            _homeSheet.UpdateLevelText(level);
        }

        private async UniTask InitializeLiveOp(HomeSheet view)
        {
            //await _liveOpRepository.InitializeAsync();
            // var opStates = new List<UniTask<(LiveOpEntryView entryView, LiveOpMetadata liveOpMetadata)>>();
            // var liveOpDatabase = _liveOpRepository.Get();
            // foreach (var liveOpType in _leftLiveOpTypes)
            // {
            //     var liveOpMetadata = liveOpDatabase.GetByType(liveOpType);
            //     var task = view.CreateLiveOpView(new HomeLiveOpState
            //     {
            //         MetaData = liveOpMetadata,
            //         IsLeftPlacement = true
            //     });
            //     opStates.Add(task.ContinueWith(entryView => (entryView, liveOpMetadata)));
            // }

            // foreach (var liveOpType in _rightLiveOpTypes)
            // {
            //     var liveOpMetadata = liveOpDatabase.GetByType(liveOpType);
            //     var task = view.CreateLiveOpView(new HomeLiveOpState
            //     {
            //         MetaData = liveOpMetadata,
            //         IsLeftPlacement = false
            //     });
            //     opStates.Add(task.ContinueWith(entryView => (entryView, liveOpMetadata)));
            // }
            //
            // if (opStates.Count == 0)
            //     return;

            // var liveOpEntryViews = await UniTask.WhenAll(opStates);
            // foreach (var tuple in liveOpEntryViews)
            // {
            //     var liveOpEntryPresenter =
            //         new LiveOpEntryPresenter(tuple.entryView, tuple.liveOpMetadata, _shopItemUseCase,
            //             _transitionService);
            //     liveOpEntryPresenter.Initialize();
            //     liveOpEntryPresenter.AddTo(ref _bag);
            //     liveOpEntryPresenterDict[tuple.liveOpMetadata.LiveOpType] = liveOpEntryPresenter;
            // }
        }

        private async UniTask OnEnter(
            ReactiveCommand<Unit> resetCommand,
            ReactiveCommand<Unit> enterCommand,
            HomeViewState state)
        {
            resetCommand.Execute(Unit.Default);
            /*
            var levelModel = await _levelUseCase.GetModel(GameMode.Campaign);
            mapCellDatas.Value = CreateLevelCellsWithStars(levelModel.CurrentLevel.Value);
            if (await _remoteConfigUseCase.IsLevelIgnoreLobby(levelModel.CurrentLevel.Value))
            {
                _homeAnimation.SetActive(false);
            }
            else
            {
                _homeAnimation.SetActive(true);
                await _homeAnimation.PlayEnter();
                enterCommand.Execute(Unit.Default);
                _isLeft = false;
                _tickCts?.Cancel();
                _tickCts?.Dispose();
                _tickCts = null;
                _tickCts = new CancellationTokenSource();
                UpdateLiveOpNotiAsync(_tickCts.Token);
            }
            */
            // var levelModel = await _levelUseCase.GetModel();
            // state.SelectedLevel.Value =
            //     ResolveSelectedLevel(_levelProgressUseCase.SelectedLevel, levelModel.CurrentLevel.Value);
            // state.ShowPreBooster.Value = false;
            enterCommand.Execute(Unit.Default);
            _isLeft = false;
            _tickCts?.Cancel();
            _tickCts?.Dispose();
            _tickCts = null;
            _tickCts = new CancellationTokenSource();
            // UpdateLiveOpNotiAsync(_tickCts.Token);
        }

        private async UniTask OnLeave(ReactiveCommand<Unit> leaveCommand)
        {
            if (_energyModel.IsEmpty)
            {
                ShowAddMoreEnergy();
                return;
            }

            if (_isLeft)
                return;

            _isLeft = true;
            leaveCommand.Execute(Unit.Default);
            if (_homeAnimation != null)
            {
                await _homeAnimation.PlayLeave();
            }
            await _energyUseCase.SpendEnergy(_energyModel);
            // AudioManager.StopAllMusic();
            StartLevel.Execute(Unit.Default);
            // homeAnimation.SetActive(false);
            _tickCts?.Cancel();
            _tickCts?.Dispose();
            _tickCts = null;
        }

        // private async UniTask ShowProfile()
        // {
        //     _profilePresenter = await _transitionService.ShowProfileModal("lobby_screen");
        //     _profilePresenter.OnClickButtonSaveProfile.Subscribe(_ => SetLobbyProfile(_homeSheet).Forget())
        //                      .AddTo(ref _bag);
        // }


        // private async UniTask SetLobbyProfile(HomeSheet view)
        // {
        //     var currentAvatarID = await _profileUseCase.GetSelectedProfileElement(ProfileElementType.Avatar);
        //     var currentFrameID = await _profileUseCase.GetSelectedProfileElement(ProfileElementType.Frame);
        //
        //     var avatar = _avatarRepository.Get().GetByType(currentAvatarID).icon;
        //     var frame = _frameRepository.Get().GetByType(currentFrameID).icon;
        //     var frameBackGround = _frameRepository.Get().GetByType(currentFrameID).iconBackGround;
        //
        //     view.SetPlayerProfile(avatar, frame, frameBackGround);
        // }

        private void OnClickedSettingButton(Unit _)
        {
            // _transitionService.ShowSettingModal(SettingLayoutType.HideButton, false, "lobby_screen").Forget();
            _transitionService.ShowSettingModal().Forget();
        }

        private void OnClickedAddGold()
        {
            AddGoldCommand.Execute("home_top_currency_bar");
        }

        private async UniTaskVoid ShowAddMoreEnergy()
        {
            // var presenter = await _transitionService.ShowBuyEnergyModal(false, "lobby_screen");
            // presenter.AddMoreGoldCommand
            //          .Subscribe(_ =>
            //          {
            //              _transitionService.CloseAllPopup();
            //              AddGoldCommand.Execute("buy_energy_modal");
            //          })
            //          .AddTo(ref _bag);
            Debug.LogError("Chưa làm buy energy modal");
        }

        // private async UniTask UpdateLiveOpNotiAsync(CancellationToken token)
        // {
        //     try
        //     {
        //         while (!token.IsCancellationRequested)
        //         {
        //             //Update daily reward noti
        //             if (liveOpEntryPresenterDict.TryGetValue(LiveOpType.Daily, out var daily))
        //             {
        //                 var dailyRewardModel = await _dailyRewardsUseCase.GetModel();
        //                 bool isNoti = false;
        //                 var canClaimReward = dailyRewardModel.CurrentMilestone < _dailyRewardsDatabase.Count;
        //                 isNoti = canClaimReward || isNoti;

        //                 daily.ShowNoti(isNoti);
        //             }

        //             await UniTask.Delay(1000, cancellationToken: token);
        //         }
        //     }
        //     catch (OperationCanceledException)
        //     {
        //     }
        // }

        // private async UniTask OnSelectLevel(int selectedLevel, HomeViewState state)
        // {
        //     if (_transitionService.IsModalInTransition)
        //         return;
        //     var canSelect = await TrySelectLevel(selectedLevel);
        //     if (!canSelect) return;
        //
        //
        //     var preGameplayPresenter = await _transitionService.ShowPreBoosterModal("LobbyScreen");
        //     state.ShowPreBooster.Value = true;
        //     preGameplayPresenter.PreBooster.SubscribeToReactiveProperty(PreBooster).AddTo(ref _bag);
        //     preGameplayPresenter.AddMoreGoldCommand
        //                         .Subscribe(_ =>
        //                         {
        //                             _transitionService.CloseAllPopup();
        //                             AddGoldCommand.Execute("pre_booster_modal");
        //                         });
        //     var isPlay = await preGameplayPresenter.OnPlayConfirmed.ToNextValueUniTask();
        //     if (isPlay)
        //     {
        //         StartLevel.Execute(PreBooster.Value);
        //     }
        //     else
        //     {
        //         state.ShowPreBooster.Value = false;
        //     }
        //     
        // }

        // private async UniTask<bool> TrySelectLevel(int selectedLevel)
        // {
        //     var levelModel = await _levelUseCase.GetModel(GameMode.Campaign);
        //     if (selectedLevel < 1 || selectedLevel > levelModel.CurrentLevel.Value)
        //         return false;
        //
        //     _levelProgressUseCase.SetCurrentLevelSelected(selectedLevel);
        //     return true;
        // }

        protected override void OnDispose(HomeSheet view)
        {
            UnmapRoutes();
            _bag.Dispose();
            _tickCts?.Cancel();
            _tickCts?.Dispose();
            _tickCts = null;
        }
    }
}