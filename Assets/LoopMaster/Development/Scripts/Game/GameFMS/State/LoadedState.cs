using System;
using Cysharp.Threading.Tasks;
using LoopMaster.Core.Domain;
using LoopMaster.Core.Shared;
using LoopMaster.Development.Scripts.Input;
using R3;
using Stateless;
using VitalRouter;

namespace LoopMaster.Development.Scripts.Game.GameFMS.State
{
   public class LoadedState : BaseGameState, IDisposable
    {
        private readonly ITouch _touchInput;
        private readonly TransitionService _transitionService;
        private readonly ICommandSubscribable _subscribable;
        // private readonly LevelStatsUseCase _levelStatsUseCase;
        private DisposableBag _bag;
        private Subscription _subscription;
        private IDisposable _settingDisposable;
        private IDisposable _touchSubscription;
        private Subscription _unlockedCellSubscription;
        public LoadedState(GameStateMachine stateMachine, GameContext context, ITouch touchInput,
            TransitionService transitionService, ICommandSubscribable subscribable)
            : base(stateMachine, context)
        {
            _touchInput = touchInput;
            _transitionService = transitionService;
            _subscribable = subscribable;
            // _levelStatsUseCase = levelStatsUseCase;

            stateMachine.Configure(GameState.Loaded)
                        .OnEntryFrom(GameCommand.WaitForInput, OnEntry, "LoadedState OnEntry")
                        .Permit(GameCommand.Start, GameState.Started)
                        .Permit(GameCommand.Pause, GameState.Paused);
        }

        private void OnEntry()
        {
            // AudioManager.StopAllMusic();
            // _settingDisposable = Context.GameplayPresenter.SettingCommand
            //                             .Subscribe(HandleSettingCommand)
            //                             .AddTo(ref _bag);
            // _settingDisposable.AddTo(ref _bag);
            // _levelStatsUseCase.ResetStats();
            // _touchSubscription = _touchInput.TouchBeganCommand
                                            // .Subscribe(_ => HandleTouchBegan())
                                            // .AddTo(ref _bag);
            PlayEntryAnimation().Forget();
        }
        private async UniTask PlayEntryAnimation()
        {
            await UniTask.WaitUntil(() => Context.GameplayPresenter.IsInitialized);
            await UniTask.Delay(TimeSpan.FromSeconds(0.3f));
            // if (Context.LevelType == LevelType.Hard || Context.LevelType == LevelType.SuperHard)
            // {
            //     await Context.ScreenPresenter.View.ShowWarningAnimation(Context.LevelType);
            // }
            HandleTouchBegan();
            _touchInput.IsActive = true;
        }
        private void HandleSettingCommand(Unit _)
        {
            if (StateMachine.CanFire(GameCommand.Pause))
            {
                StateMachine.Fire(GameCommand.Pause);
            }
        }
        private void HandleTouchBegan()
        {
            if (StateMachine.CanFire(GameCommand.Start))
            {
                _touchSubscription?.Dispose();
                _touchSubscription = null;
                StateMachine.Fire(GameCommand.Start);
            }
        }
        public void Dispose()
        {
            _bag.Dispose();
        }
    }
}
