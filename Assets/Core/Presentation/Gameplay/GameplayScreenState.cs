using LoopMaster.Core.Domain;
using MXEngine.MXEngine.MVP;
using R3;

namespace Core.Presentation.Gameplay
{
    public class GameplayScreenState : ViewState
    {
        public ReactiveCommand PauseCommand { get; } = new();
        public ReactiveProperty<float> Progress { get; } = new();
        public ReactiveProperty<int> CurrentCapacity { get; } = new();
        public int MaxCapacity { get; set; }
        public LevelType LevelType { get; set; }
        public int CurrentLevel { get; set; }
    }
}