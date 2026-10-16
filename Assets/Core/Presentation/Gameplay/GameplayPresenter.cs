using System;
using Cysharp.Threading.Tasks;
using LoopMaster.Core.Domain;
using MXEngine.MXEngine.MVP;
using R3;

namespace Core.Presentation.Gameplay
{
    public class GameplayPresenter : ScreenPresenter<GameplayScreen, GameplayScreenState>
    {
        private readonly int _currentLevel;
        private readonly LevelType _levelType;
        // [Inject] private ICommandPublisher _publisher;
        // [Inject] private ICommandSubscribable _subscribable;
        public ReactiveProperty<int> RoadOccupied { get; } = new();
        public ReactiveCommand PauseGameCommand { get; } = new();
        private DisposableBag _bag;
        private readonly int _capacity;
        private readonly int _maxCapacity;
        
        
        
        public GameplayPresenter(GameplayScreen view, int currentLevel, LevelType levelType,
        int capacity, int maxCapacity) : base(view)
        {
            _currentLevel = currentLevel;
            _levelType = levelType;
            _capacity = capacity;
            _maxCapacity = maxCapacity;
        }

        protected override UniTask Initialize(Memory<object> args, GameplayScreenState state, GameplayScreen view)
        {
            state.PauseCommand.Subscribe(x => PauseGameCommand.Execute(x)).AddTo(ref _bag);
            
            
            state.CurrentLevel = _currentLevel;
            state.LevelType = _levelType;
            state.MaxCapacity = _maxCapacity;
            state.CurrentCapacity.Value = _capacity;
            RoadOccupied.Subscribe(capacity => state.CurrentCapacity.Value = capacity).AddTo(ref _bag);
            return UniTask.CompletedTask;
        }

        public async UniTask MoveOut()
        {
            await View.MoveOut();
        }
    }
}