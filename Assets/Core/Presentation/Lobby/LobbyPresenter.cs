using System;
using Core.APIGateway.Level;
using Core.Domain.Currency;
using Core.Presentation.Currency;
using Core.Presentation.Lobby.Home;
using Core.Presentation.Lobby.Shop;
using Core.UseCase.Level;
using Core.Utility;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;
using R3;
using VContainer;

namespace Core.Presentation.Lobby
{
    public sealed class LobbyPresenter : ScreenPresenter<LobbyScreen, LobbyViewState>
    {
        private HomePresenter _home;
        private SheetPresenter<ShopSheet, ViewState> _shop;
        private CurrencyPresenter _currencyPresenter;
        private DisposableBag _subscriptions;
        [Inject] private LevelUseCase _levelUseCase;
        [Inject] private CurrencyPresenterFactory _currencyPresenterFactory;
        public ReactiveCommand Play { get; } = new();

        public LobbyPresenter(LobbyScreen view) : base(view)
        {
        }

        protected override async UniTask Initialize(Memory<object> args, LobbyViewState state, LobbyScreen view)
        {
            var levelModel = await _levelUseCase.GetModel();
            await view.TabGroup.InitializeAsync(home =>
            {
                _home = new HomePresenter(home);
                _home.Initialize();
                _home.Play.Subscribe(_ => Play.Execute(Unit.Default)).AddTo(ref _subscriptions);
                levelModel.CurrentLevel.SubscribeToReactiveProperty(_home.Level).AddTo(ref _subscriptions);
                if (home.CurrencyView != null && _currencyPresenterFactory != null)
                {
                    _currencyPresenter = _currencyPresenterFactory.Create(
                        home.CurrencyView,
                        CurrencyType.Gold,
                        () => SelectTabAsync(0, state).Forget(UnityEngine.Debug.LogException));
                    _currencyPresenter.Initialize();
                }
            }, shop =>
            {
                _shop = new SheetPresenter<ShopSheet, ViewState>(shop);
                _shop.Initialize();
            });
            state.SelectTab.Subscribe(index => SelectTabAsync(index, state).Forget(UnityEngine.Debug.LogException)).AddTo(ref _subscriptions);
        }

        private async UniTask SelectTabAsync(int index, LobbyViewState state)
        {
            if (await View.TabGroup.SelectAsync(index)) state.SelectedTab.Value = index;
        }

        protected override UniTask Cleanup(Memory<object> args, LobbyViewState state, LobbyScreen view)
        {
            // Navigator is enumerating lifecycle listeners here; do not remove this listener mid-iteration.
            Dispose(state, view);
            state.Dispose();
            return UniTask.CompletedTask;
        }
        protected override void Dispose(LobbyViewState state, LobbyScreen view)
        {
            _subscriptions.Dispose();
            _currencyPresenter?.Dispose();
            _home?.Dispose();
            _shop?.Dispose();
            Play.Dispose();
        }
    }
}
