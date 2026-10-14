using System;
using Core.Presentation.Lobby.Home;
using Core.Presentation.Lobby.Shop;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;
using R3;

namespace Core.Presentation.Lobby
{
    public sealed class LobbyPresenter : ScreenPresenter<LobbyScreen, LobbyViewState>
    {
        private readonly int _level;
        private HomePresenter _home;
        private SheetPresenter<ShopSheet, ViewState> _shop;
        private DisposableBag _subscriptions;
        public ReactiveCommand Play { get; } = new();
        public LobbyPresenter(LobbyScreen view, int level) : base(view) => _level = level;

        protected override async UniTask Initialize(Memory<object> args, LobbyViewState state, LobbyScreen view)
        {
            await view.TabGroup.InitializeAsync(home =>
            {
                _home = new HomePresenter(home, _level);
                _home.Initialize();
                _home.Play.Subscribe(_ => Play.Execute(Unit.Default)).AddTo(ref _subscriptions);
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
            _home?.Dispose();
            _shop?.Dispose();
            Play.Dispose();
        }
    }
}
