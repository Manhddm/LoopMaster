using MXEngine.MXEngine.MVP;
using R3;

namespace Core.Presentation.PauseGame
{
    public class PauseGameState : ViewState
    {
        public ReactiveCommand CloseCommand { get; } = new();
        public ReactiveCommand ResumeCommand { get; } = new();
        public ReactiveCommand RestartCommand { get; } = new();
        public ReactiveCommand QuitCommand { get; } = new();

    }
}