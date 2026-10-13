using LoopMaster.Core.Domain;
using MXEngine.MXEngine.MVP;
using R3;

namespace LoopMaster.Development.Scripts.UI.Gameplay
{
    public class GameplayScreenState : ViewState
    {
        public ReactiveProperty<float> Progress { get; } = new();
        public ReactiveProperty<int> CurrentCapacity { get; } = new();
        public int MaxCapacity { get; set; }
        public LevelType LevelType { get; set; }
        public int CurrentLevel { get; set; }
    }
}