using Cysharp.Threading.Tasks;
using LoopMaster.Core.Domain;
using UnityEngine;

namespace LoopMaster.Development.Scripts.Game.GameFMS.State
{
    public sealed class WonState : BaseGameState
    {
        public WonState(GameStateMachine stateMachine, GameContext context, PuzzleSession session) : base(stateMachine, context)
        {
            stateMachine.Configure(GameState.Won)
                .OnEntryAsync(OnEntry, "WonState OnEntry");
        }

        private async UniTask OnEntry()
        {
            // Context.GameStopwatch.Stop();
            // Context.CanSuspend = false;
            // _cameraController.ShowOverview(true);
            // Context.GameplayPresenter.MoveOut(); Todo:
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
        }
    }
}
