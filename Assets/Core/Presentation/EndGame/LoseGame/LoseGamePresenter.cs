using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Core.Domain.Currency;
using Core.Presentation.Shared;
using Core.UseCase.Currency;
using Core.Utility;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;
using R3;
using VContainer;
using VitalRouter;

namespace Core.Presentation.EndGame.LoseGame
{
    public class LoseGamePresenter : ModalPresenter<LoseGameModal, LoseGameViewState>
    {
        private CurrencyUseCase _currencyUseCase;
        private TransitionService _transitionService;
        // private RewardedService _rewardedService;
        private ICommandPublisher _publisher;
        // private LevelStatsUseCase _levelStatsUseCase;
        // private RemoteConfigUseCase _remoteConfigUseCase;
        private CurrencyModel _goldModel;

        private DisposableBag _bag;
        private readonly ReactiveCommand<bool> _continueCommand = new();
        private bool _hasPlayedChangeContent;
        private int GoldCost = 200;
        private readonly float _reviveTime;
        private readonly string _location;
        // private IShopItemRepository _shopItemRepository;
        // private PurchaseService _purchaseService;
        // private InAppPurchaseUseCase _inAppPurchaseUseCase;
        public UniTask<bool> IsContinue => _continueCommand.ToNextValueUniTask();
        public LoseGamePresenter(LoseGameModal view, string location) : base(view)
        {
            // _reviveTime = reviveTime;
            _location = location;
        }
        
        [Inject]
        public void Construct(CurrencyUseCase currencyUseCase, TransitionService transitionService, ICommandPublisher commandPublisher)
        {
            _currencyUseCase = currencyUseCase;
            // _shopItemRepository = shopItemRepository;
            // _purchaseService = purchaseService;
            _transitionService = transitionService;
            // _rewardedService = rewardedService;
            // _inAppPurchaseUseCase = inAppPurchaseUseCase;
            _publisher = commandPublisher;
            // _levelStatsUseCase = levelStatsUseCase;
            // _remoteConfigUseCase = remoteConfigUseCase;
        }
        
        protected override async UniTask Initialize(Memory<object> args, LoseGameViewState state, LoseGameModal view)
        {
            // var shopItemDatabase = _shopItemRepository.Get();
            // var reviveBundleMetadata = shopItemDatabase.GetByType(PackType.ReviveBundle);
            // var productMetadata = _inAppPurchaseUseCase.GetProductMetadata(PackType.ReviveBundle);
            // reviveBundleMetadata.Product = productMetadata;
            // state.ReviveBundleMetadata = reviveBundleMetadata;
            
            //GoldCost = _remoteConfigUseCase.GetConfigRevivePrice(_levelStatsUseCase.ReviveTime);
            GoldCost = 900;
            state.ReviveGoldAmount.Value = GoldCost;
            state.WatchAdsCommand
                 .Subscribe(_ => OnWatchAdsButtonClicked().Forget())
                 .AddTo(ref _bag);
            state.SpendGoldCommand
                 .Subscribe(state.EnableContinueGroup,
                     (_, enableCommand) => OnSpendGoldButtonClicked(enableCommand).Forget())
                 .AddTo(ref _bag);
            state.CloseCommand
                 .SubscribeAwait(OnCloseButtonClicked)
                 .AddTo(ref _bag);
            // state.ReviveTime.Value = _reviveTime;
            // state.PurchaseBundleCommand
            //      .SubscribeAwait(OnPurchaseAsync)
            //      .AddTo(ref _bag);

            //_transitionService.ShowCurrencyActivity().Forget();
            _goldModel = await _currencyUseCase.GetModel(CurrencyType.Gold);
            //_goldModel.Value.Subscribe(state.CanShowSpendGoldButton,
            //              static (amount, canShow) => canShow.Value = true)
            //          .AddTo(ref _bag);
            // state.CanShowWatchAdsButton.Value = await _rewardedService.CheckRewardedAvailable(AdsLocation.RewardedTimeout);
            
            // _ = _publisher.PublishAsync(new OpenPopupCommand
            // {
            //     Location = _location,
            //     Id = View.Identifier
            // });
        }
        
        /*
        private async ValueTask OnPurchaseAsync(ShopItemMetadata metadata, CancellationToken token)
        {
            _publisher.PublishAsync(new ClickPopupCommand
            {
                Id = View.Identifier,
                Location = _location,
                Click = "purchase_bundle"
            });
            await _transitionService.ShowLoadingActivity(true);
            var isPurchased = await _purchaseService.PurchaseOnly(metadata, View.Identifier, token);
            if (!isPurchased)
                return;

            await UniTask.Delay(1000, cancellationToken: token);
            var rewardItems = new List<ShopItem>();
            rewardItems.AddRange(metadata.BundleItems);
            rewardItems.Add(metadata.MainItem);
            var rewardPresenter =
                await _transitionService.ShowReceiveRewardModal(View.Identifier, rewardItems.ToArray());
            await _transitionService.ShowLoadingActivity(false);
            await rewardPresenter.ClaimedCommand.ToNextValueUniTask(token);
            await UniTask.Delay(500, cancellationToken: token);
            _transitionService.ClosePopup().Forget();
            _continueCommand.Execute(true);
            _levelStatsUseCase.ReviveTime++;
        }
        */

        protected override void Dispose(LoseGameViewState state, LoseGameModal view)
        {
            _bag.Dispose();
        }

        private async ValueTask OnCloseButtonClicked(Unit _, CancellationToken cancellationToken)
        {
            if (!_hasPlayedChangeContent)
            {
                _hasPlayedChangeContent = true;
                View.PlayChangeContent();
                return;
            }

            await _transitionService.ClosePopup();
            _continueCommand.Execute(false);
            //_publisher.PublishAsync(new ShowInterstitialCommand(AdsLocation.LoseModalCloseButton));
            // _publisher.PublishAsync(new ClickPopupCommand
            // {
            //     Id = View.Identifier,
            //     Location = _location,
            //     Click = "close_button"
            // });
        }

        private UniTask OnWatchAdsButtonClicked()
        {
            // var isRewarded = await _rewardedService.ShowRewarded($"video_revive");
            var isRewarded = true;
            if (isRewarded)
            {
                // Phải đóng popup trước khi báo continue, nếu không modal vẫn phủ lên bàn chơi.
                ClosePopup("watch_ads");
                // _levelStatsUseCase.ReviveTimeByAds++;
                // _levelStatsUseCase.ReviveTime++;
                // _levelStatsUseCase.LastReviveTime = DateTime.Now;
                //_transitionService.ShowCurrencyActivity(false).Forget();
                _continueCommand.Execute(true);
            }
            return UniTask.CompletedTask;
        }

        private async UniTaskVoid OnSpendGoldButtonClicked(ReactiveProperty<bool> enableCommand)
        {
            enableCommand.Value = false;
            if (_goldModel.Value.Value >= GoldCost)
            {
                await _currencyUseCase.SpendCurrency(_goldModel, GoldCost, View.Identifier);
                _currencyUseCase.PublishUpdateCommand(CurrencyType.Gold).Forget();
                await UniTask.Delay(TimeSpan.FromSeconds(0.5f), ignoreTimeScale: true);
                ClosePopup("spend_gold");
                //_transitionService.ShowCurrencyActivity(false).Forget();
                // _levelStatsUseCase.ReviveTime++;
                _continueCommand.Execute(true);
            }
            else
            {
                // var miniShopPresenter = await _transitionService.ShowMiniShopModal(View.Identifier);
                // ShowPanel(false);
                // await miniShopPresenter.CloseTask;
                // ShowPanel(true);
            }

            enableCommand.Value = true;
        }

        private void ClosePopup(string reason)
        {
            _transitionService.ClosePopup();
            // _publisher.PublishAsync(new ClickPopupCommand
            // {
            //     Id = View.Identifier,
            //     Location = _location,
            //     Click = reason
            // });
        }

        protected override UniTask WillPushEnter(Memory<object> args, LoseGameViewState state, LoseGameModal view)
        {
            _transitionService.ShowCurrencyActivity(true).Forget();
            // _transitionService.ShowStarterPackActivity(true, View.Identifier).Forget();
            return UniTask.CompletedTask;
        }

        protected override UniTask WillPushExit(Memory<object> args, LoseGameViewState state, LoseGameModal view)
        {
            _transitionService.ShowCurrencyActivity(false).Forget();
            // _transitionService.ShowStarterPackActivity(false, View.Identifier).Forget();
            return UniTask.CompletedTask;
        }

        protected override UniTask WillPopEnter(Memory<object> args, LoseGameViewState state, LoseGameModal view)
        {
            _transitionService.ShowCurrencyActivity(true).Forget();
            // _transitionService.ShowStarterPackActivity(true, View.Identifier).Forget();
            return UniTask.CompletedTask;
        }

        protected override UniTask WillPopExit(Memory<object> args, LoseGameViewState state, LoseGameModal view)
        {
            _transitionService.ShowCurrencyActivity(false).Forget();
            // _transitionService.ShowStarterPackActivity(false, View.Identifier).Forget();
            return UniTask.CompletedTask;
        }

        public void ShowPanel(bool isShow)
        {
            View.ShowPanel(isShow);
        }
    }
}