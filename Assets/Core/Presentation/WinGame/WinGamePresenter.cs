using System;
using Core.Domain.Currency;
using Core.Presentation.Currency;
using Core.UseCase.Currency;
using Core.Utility;
using Cysharp.Threading.Tasks;
using LoopMaster.Development.Scripts.Util;
using MXEngine.MXEngine.MVP;
using R3;
using VContainer;

namespace Core.Presentation.WinGame
{
    public class WinGamePresenter : ModalPresenter<WinGameModal, WinGameState>
    {
        public ReactiveCommand Play { get; } = new ReactiveCommand();
        private readonly ReactiveCommand _claimed = new ReactiveCommand();
        private DisposableBag _bag;
        private CurrencyUseCase _currencyUseCase;
        private CurrencyPresenterFactory _currencyPresenterFactory;
        private CurrencyPresenter _currencyPresenter;
        private bool _isClaiming;

        public UniTask Claimed => _claimed.AsSystemObservable().ToUniTask(true);

        public WinGamePresenter(WinGameModal view) : base(view)
        {
        }

        [Inject]
        public void Construct(CurrencyUseCase currencyUseCase, CurrencyPresenterFactory currencyPresenterFactory)
        {
            _currencyUseCase = currencyUseCase;
            _currencyPresenterFactory = currencyPresenterFactory;
        }

        protected override async UniTask Initialize(Memory<object> args, WinGameState state, WinGameModal view)
        {
            if (view.CurrencyView != null && _currencyPresenterFactory != null)
            {
                _currencyPresenter = _currencyPresenterFactory.Create(view.CurrencyView, CurrencyType.Gold);
                _currencyPresenter.Initialize();
            }

            state.Claim
                .Subscribe(_ => ClaimWithRewardAsync(false).Forget())
                .AddTo(ref _bag);

            state.ClaimAds
                .Subscribe(_ => ClaimWithRewardAsync(true).Forget())
                .AddTo(ref _bag);
        }

        private async UniTaskVoid ClaimWithRewardAsync(bool isDouble)
        {
            if (_isClaiming)
                return;
            _isClaiming = true;

            int rewardAmount = isDouble ? GameConfig.WIN_COIN_REWARD * 2 : GameConfig.WIN_COIN_REWARD;

            if (View.CurrencyView != null)
            {
                View.CurrencyView.SetHoldAutoUpdate(true);
            }

            if (_currencyUseCase != null)
            {
                var currencyModel = await _currencyUseCase.GetModel(CurrencyType.Gold);
                await _currencyUseCase.AddCurrency(currencyModel, rewardAmount, GameConfig.WIN_CLAIM_POSITION);
            }

            try
            {
                await View.PlayClaimCoinAnimationAsync(isDouble, View.GetCancellationTokenOnDestroy());
            }
            catch (OperationCanceledException)
            {
                // Bỏ qua khi modal bị hủy giữa chừng
            }

            _claimed.Execute(Unit.Default);
        }

        protected override void DidPushEnter(Memory<object> args, WinGameState state, WinGameModal view)
        {
            view.PlayCelebration().Forget(UnityEngine.Debug.LogException);
            base.DidPushEnter(args, state, view);
        }

        protected override void Dispose(WinGameState state, WinGameModal view)
        {
            _bag.Dispose();
            _currencyPresenter?.Dispose();
            base.Dispose(state, view);
        }
    }
}