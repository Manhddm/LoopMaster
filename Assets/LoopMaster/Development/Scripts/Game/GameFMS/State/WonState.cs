using Core.Shared;
using Core.UseCase.Level;
using Cysharp.Threading.Tasks;
using LoopMaster.Core.Domain;

namespace LoopMaster.Development.Scripts.Game.GameFMS.State
{
    public sealed class WonState : BaseGameState
    {
        private readonly TransitionService _transitionService;
        private readonly LevelUseCase _levelUseCase;
        public WonState(GameStateMachine stateMachine, GameContext context, TransitionService transitionService, LevelUseCase levelUseCase) : base(stateMachine, context)
        {
            _levelUseCase = levelUseCase;
            _transitionService = transitionService;
            stateMachine.Configure(GameState.Won)
                .OnEntryAsync(OnEntry, "WonState OnEntry")
                .OnExitAsync(OnExit);
        }

        private UniTask OnExit()
        {
            _transitionService.ClosePopup();
            return UniTask.CompletedTask;
        }

        private async UniTask OnEntry()
        {
            // Context.GameStopwatch.Stop();
            // Context.CanSuspend = false;
            // _cameraController.ShowOverview(true);
            await Context.GameplayPresenter.MoveOut();
            // _trayView.MoveOut();
            // AudioManager.PlaySound(SoundType._SFX_Prewin_Firework);
            // Context.ScreenPresenter.FadeMusic(true);
            // if (!Context.IsLevelReplay)
            // {
                // await _publisher.PublishAsync(new WinLevelCommand
                // {
                //     Level = Context.LevelSelected,
                //     // Duration = Context.GameStopwatch.Elapsed,
                //     // MoveUsed = Context.CurrentMove.Value,
                //     LiveUsed = Context.RetryCount,
                //     // HintUsed = Context.BoosterCount,
                // });

                // await _publisher.PublishAsync(new LevelInfoCommand()
                // {
                //     Level = Context.LevelSelected,
                //     WinStatus = "win",
                //     // ColorSequence = _matchController.GetColorSequence(),
                //     // MatchSequence = _matchController.GetMatchSequence(),
                // });

                // var winStreakModel = await _winStreakUseCase.GetModel(GameMode.Campaign);
                // await _winStreakUseCase.IncreaseStreak(winStreakModel);
            // }
            var winPresenter =  await _transitionService.ShowWinGameModal();
            var model = await _levelUseCase.GetModel();
            await _levelUseCase.IncreaseLevel(model);
            
        }
    }
}
