using System;
using Cysharp.Threading.Tasks;
using LoopMaster.Core.Domain;
using MXEngine.MXEngine.MVP;
using R3;
using Unity.VisualScripting.Dependencies.NCalc;
using VContainer;
using VitalRouter;

namespace LoopMaster.Development.Scripts.UI.Gameplay
{
    public class GameplayPresenter : ScreenPresenter<GameplayScreen, GameplayScreenState>
    {
        private readonly int _currentLevel;
        private readonly LevelType _levelType;
        // [Inject] private ICommandPublisher _publisher;
        // [Inject] private ICommandSubscribable _subscribable;
        private DisposableBag _bag;
        
        
        
        public GameplayPresenter(GameplayScreen view, int currentLevel, LevelType levelType,
        int capacity, int maxCapacity) : base(view)
        {
            _currentLevel = currentLevel;
            _levelType = levelType;
        }

        protected override UniTask Initialize(Memory<object> args, GameplayScreenState state, GameplayScreen view)
        {
            state.CurrentLevel = _currentLevel;
            state.LevelType = _levelType;
            return UniTask.CompletedTask;
        }
    }
}