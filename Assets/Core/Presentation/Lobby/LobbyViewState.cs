using MXEngine.MXEngine.MVP;
using R3;

namespace Core.Presentation.Lobby
{
    public sealed class LobbyViewState : ViewState
    {
        public ReactiveCommand<int> SelectTab { get; } = new();
        public ReactiveProperty<int> SelectedTab { get; } = new(1);
        protected override void InternalDispose()
        {
            SelectTab.Dispose();
            SelectedTab.Dispose();
        }
    }
}
