using System;
using Core.Domain.Booster;
using Core.Domain.Level;
using Core.Presentation.Gameplay;
using LoopMaster.Core.Data;
using LoopMaster.Core.Domain;
using R3;

namespace LoopMaster.Development.Scripts.Game.GameFMS
{
    public class GameContext : IDisposable
    {
        public GameplayPresenter GameplayPresenter { get; set; }
        public ReactiveProperty<int> CurrentLevel { get; } = new();
        public bool IsWon { get; set; }
        public ReactiveProperty<LevelType> CurrentLevelType { get; } = new();
        public LevelGameData LevelGameData { get; set; }
        public GameStateMachine.TriggerWithParameters<BoosterType> ChooseBoosterTrigger { get; set; }
        public GameStateMachine.TriggerWithParameters<BoosterType> BuyBoosterTrigger { get; set; }
        public GameStateMachine.TriggerWithParameters<int> ReviveTrigger { get; set; }
        public GameStateMachine.TriggerWithParameters<EndGameType> EndTrigger { get; set; }
        // public GameStateMachine.TriggerWithParameters<TutorialType> TutorialTrigger { get; set; }
        public Action OnRetry { get; set; }
        public Action OnBackToLobby { get; set; }
        public Action OnNext { get; set; }
        public Action OnPause { get; set; }
        public Action OnResume { get; set; }
        public ReactiveProperty<bool> IsBoosterBusy { get; } = new();
        public Exception LastLoadError { get; internal set; }

        public void Dispose()
        {
            OnRetry = OnBackToLobby = OnNext = OnPause = OnResume = null;
            LevelGameData = null;
            LastLoadError = null;
            CurrentLevel.Dispose();
            CurrentLevelType.Dispose();
            IsBoosterBusy.Dispose();
        }
    }
}
