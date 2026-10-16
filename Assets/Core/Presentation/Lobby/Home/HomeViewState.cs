using MXEngine.MXEngine.MVP;
using R3;

namespace Core.Presentation.Lobby.Home
{
    public sealed class HomeViewState : ViewState
    {
        public ReactiveProperty<int> Level { get; set; } = new ReactiveProperty<int>();
        public ReactiveCommand Play { get; } = new();
        protected override void InternalDispose() => Play.Dispose();
    }
}
