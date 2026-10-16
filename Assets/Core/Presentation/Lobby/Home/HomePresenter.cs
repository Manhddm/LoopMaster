using Core.Utility;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;
using R3;

namespace Core.Presentation.Lobby.Home
{
    public sealed class HomePresenter : SheetPresenter<HomeSheet, HomeViewState>
    {
        private DisposableBag _subscriptions;
        public ReactiveCommand Play { get; } = new();
        public ReactiveProperty<int> Level { get; } = new();

        public HomePresenter(HomeSheet view) : base(view)
        {
            
        }
        protected override UniTask Initialize(HomeViewState state, HomeSheet view)
        {
            Level.SubscribeToReactiveProperty(state.Level).AddTo(ref _subscriptions);
            state.Play.Subscribe(_ => Play.Execute(Unit.Default)).AddTo(ref _subscriptions);
            return UniTask.CompletedTask;
        }
        protected override void OnDispose(HomeSheet view)
        {
            _subscriptions.Dispose();
            Play.Dispose();
        }
    }
}
