using MXEngine.MXEngine.MVP;
using R3;

namespace Core.Presentation.Lobby.Home
{
    public sealed class HomeViewState : ViewState
    {
        public int Level { get; set; } = 1;
        public ReactiveCommand Play { get; } = new();
        protected override void InternalDispose() => Play.Dispose();
    }
}
