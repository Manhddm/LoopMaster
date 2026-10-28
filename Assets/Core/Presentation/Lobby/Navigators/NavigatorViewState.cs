using MXEngine.MXEngine.MVP;
using R3;

namespace Core.Presentation.Lobby.Navigators
{
    public class NavigatorViewState : ViewState
    {
        public ReactiveProperty<bool> IsSelected { get; } = new(false);
        public ReactiveCommand<string> SwitchCommand { get; } = new();
    }
}