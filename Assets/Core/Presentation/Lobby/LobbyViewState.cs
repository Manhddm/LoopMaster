using Core.Presentation.Lobby.Navigators;
using MXEngine.MXEngine.MVP;
using R3;

namespace Core.Presentation.Lobby
{
    public sealed class LobbyViewState : ViewState
    {
        public NavigatorViewState HomeNavigatorViewState { get; } = new();
        public NavigatorViewState ShopNavigatorViewState { get; } = new();

        public ReactiveCommand<NavigatorView> SelectCommand { get; } = new();
        public ReactiveProperty<bool> EnableAdHolder { get; } = new();
    }
}
