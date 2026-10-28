using System;
using Core.Presentation.Shared;
using Cysharp.Threading.Tasks;
using JSAM;
using LoopMaster.Development.Scripts.Game.Session;
using LoopMaster.Core.Domain;
using R3;
using VitalRouter;

namespace LoopMaster.Development.Scripts.Game.GameFMS.State
{
    public sealed class EndedState : BaseGameState, IDisposable
    {
        private readonly TransitionService _transitionService;
        private readonly ICommandPublisher _publisher;
        private DisposableBag _bag;
        public EndedState(GameStateMachine stateMachine, GameContext context,
            TransitionService transitionService, ICommandPublisher publisher) : base(stateMachine, context)
        {
            _transitionService = transitionService;
            _publisher = publisher;
            stateMachine.Configure(GameState.Ended)
                .OnEntryFromAsync(Context.EndTrigger, OnEntry, "EndedState OnEntry")
                .Permit(GameCommand.Revive, GameState.Started)
                .Permit(GameCommand.Lose, GameState.Lost)
                .Permit(GameCommand.Win, GameState.Won);
        }
        private UniTask OnEntry(EndGameType endGameType)
        {
            // Context.GameStopwatch.Stop();
            // Context.GameplayPresenter.FadeMusic(true);
            // Context.CanSuspend = false;
            return endGameType switch
            {
                // EndGameType.OutOfTime => ProcessReviveOutOfTime(),
                EndGameType.CantSolve => ProcessRevive(),
                _ => UniTask.CompletedTask
            };
        }

        private async UniTask ProcessRevive()
        {
            // AudioManager là optional: có thể chưa tồn tại trong EditMode test / scene không có audio.
            if (AudioManager.Instance != null)
            {
                AudioManager.FadeMainMusicOut(0.4f);
                AudioManager.PlaySound(LoopMasterAudioSounds.fail_window);
            }
            await UniTask.WaitWhile(() => _transitionService.IsModalInTransition);
            var presenter = await _transitionService.ShowLoseGameModal( "game_play_screen");
            var isContinue = await presenter.IsContinue;
            if (isContinue)
            {
                // Context.RetryCount++;
                StateMachine.Fire(Context.ReviveTrigger, 2);
                // TurnOnBGMMusic();
            }
            else
            {
                StateMachine.FireAsync(GameCommand.Lose);
            }
        }
        public void Dispose()
        {
            _bag.Dispose();
        }
    }
}
