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
        public ReactiveProperty<int> MaxCapacity { get; } = new();
        public Booster.BoosterViewState ExtraSlot { get; } = new();
        public LevelType LevelType { get; set; }
        public int CurrentLevel { get; set; }

        protected override void InternalDispose()
        {
            PauseCommand.Dispose();
            Progress.Dispose();
            CurrentCapacity.Dispose();
            MaxCapacity.Dispose();
            ExtraSlot.Dispose();
        }
    }
}
