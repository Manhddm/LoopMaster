using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;
using R3;

namespace Core.Presentation.Lobby.Home
{
    public sealed class HomePresenter : SheetPresenter<HomeSheet, HomeViewState>
    {
        private readonly int _level;
        private DisposableBag _subscriptions;
        public ReactiveCommand Play { get; } = new();
        public HomePresenter(HomeSheet view, int level) : base(view) => _level = level;
        protected override UniTask Initialize(HomeViewState state, HomeSheet view)
        {
            state.Level = _level;
            state.Play.Take(1).Subscribe(_ => Play.Execute(Unit.Default)).AddTo(ref _subscriptions);
            return UniTask.CompletedTask;
        }
        protected override void OnDispose(HomeSheet view)
        {
            _subscriptions.Dispose();
            Play.Dispose();
        }
    }
}
