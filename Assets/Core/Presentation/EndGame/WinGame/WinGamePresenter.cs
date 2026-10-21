using System;
using Core.Domain.Currency;
using Core.Presentation.Currency;
using Core.Presentation.Shared;
using Core.UseCase.Currency;
using Cysharp.Threading.Tasks;
using LoopMaster.Development.Scripts.Util;
using MXEngine.MXEngine.MVP;
using R3;
using UnityEngine;
using VContainer;

namespace Core.Presentation.EndGame.WinGame
{
    public class WinGamePresenter : ModalPresenter<WinGameModal, WinGameState>
    {
        public ReactiveCommand Play { get; } = new ReactiveCommand();
        private readonly ReactiveCommand _claimed = new ReactiveCommand();
        private DisposableBag _bag;
        private CurrencyUseCase _currencyUseCase;
        private CurrencyPresenterFactory _currencyPresenterFactory;
        private TransitionService _transitionService;
        private bool _isClaiming;

        public UniTask Claimed => _claimed.AsSystemObservable().ToUniTask(true);

        public WinGamePresenter(WinGameModal view) : base(view)
        {
        }

        [Inject]
        public void Construct(CurrencyUseCase currencyUseCase, CurrencyPresenterFactory currencyPresenterFactory, TransitionService transitionService)
        {
            _currencyUseCase = currencyUseCase;
            _currencyPresenterFactory = currencyPresenterFactory;
            _transitionService = transitionService;
        }

        protected override UniTask Initialize(Memory<object> args, WinGameState state, WinGameModal view)
        {
            state.Claim
                .Subscribe(_ => ClaimWithRewardAsync(false).Forget())
                .AddTo(ref _bag);

            state.ClaimAds
                .Subscribe(_ => ClaimWithRewardAsync(true).Forget())
                .AddTo(ref _bag);

            return UniTask.CompletedTask;
        }

        private async UniTaskVoid ClaimWithRewardAsync(bool isDouble)
        {
            if (_isClaiming)
                return;
            _isClaiming = true;

            int rewardAmount = isDouble ? GameConfig.WIN_COIN_REWARD * 2 : GameConfig.WIN_COIN_REWARD;
            int flyCoinCount = isDouble ? 15 : 10;

            // 1. Lưu lại vị trí xuất phát của coin từ rương trước khi ẩn content
            Vector3 startPos = View.GetRewardClaimWorldPosition(isDouble);

            // 2. Ẩn toàn bộ content UI của WinGameModal, chỉ giữ lại doneParticle pháo hoa
            View.HideContentOnClaim();

            // 3. Đảm bảo CurrencyEndgameActivity đang hiển thị trên HUD
            CurrencyEndGamePresenter currencyPresenter = null;
            if (_transitionService != null)
            {
                currencyPresenter = await _transitionService.ShowCurrencyActivity(true, false);
            }

            if (currencyPresenter != null)
            {
                currencyPresenter.HoldGoldAutoUpdate(true);
            }

            if (_currencyUseCase != null)
            {
                var currencyModel = await _currencyUseCase.GetModel(CurrencyType.Gold);
                await _currencyUseCase.AddCurrency(currencyModel, rewardAmount, GameConfig.WIN_CLAIM_POSITION);
            }

            if (currencyPresenter != null)
            {
                try
                {
                    await currencyPresenter.PlayFlyCoinsAsync(startPos, flyCoinCount, View.GetCancellationTokenOnDestroy());
                }
                catch (OperationCanceledException)
                {
                    // Bỏ qua khi modal bị hủy giữa chừng
                }
            }

            // 4. Tắt CurrencyEndgameActivity khi nhận tiền xong
            if (_transitionService != null)
            {
                await _transitionService.ShowCurrencyActivity(false);
            }

            _claimed.Execute(Unit.Default);
        }

        protected override void DidPushEnter(Memory<object> args, WinGameState state, WinGameModal view)
        {
            view.PlayCelebration().Forget(UnityEngine.Debug.LogException);
            if (_transitionService != null)
            {
                _transitionService.ShowCurrencyActivity(true, false).Forget(UnityEngine.Debug.LogException);
            }
            base.DidPushEnter(args, state, view);
        }

        protected override void Dispose(WinGameState state, WinGameModal view)
        {
            _bag.Dispose();
            if (_transitionService != null)
            {
                _transitionService.ShowCurrencyActivity(false).Forget(UnityEngine.Debug.LogException);
            }
            base.Dispose(state, view);
        }
    }
}
