using Core.Domain.Level;
using MXEngine.MXEngine.MVP;
using R3;

namespace Core.Presentation.Lobby.Home
{
    public sealed class HomeViewState : ViewState
    {
        public ReactiveCommand<Unit> SettingCommand { get; } = new();
        public ReactiveCommand<MachineAnimationState> BackToLobbyCommand { get; } = new();
        public ReactiveCommand PlayCommand { get; } = new();
        public ReactiveCommand<Unit> ResetCommand { get; } = new();
        public ReactiveCommand<Unit> EnterCommand { get; } = new();
        public ReactiveCommand<Unit> LeaveCommand { get; } = new();
        public ReactiveProperty<int> Level { get; set; } = new ReactiveProperty<int>();
        public ReactiveProperty<LevelType> LevelType { get; } = new();
    }
}
