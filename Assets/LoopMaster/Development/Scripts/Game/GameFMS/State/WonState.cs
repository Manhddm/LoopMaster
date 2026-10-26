using System;
using Core.Presentation.Shared;
using Core.UseCase.Energy;
using Core.UseCase.Level;
using Cysharp.Threading.Tasks;
using JSAM;
using LoopMaster.Core.Domain;
using LoopMaster.Development.Scripts.Util;
using Unity.VisualScripting;

namespace LoopMaster.Development.Scripts.Game.GameFMS.State
{
    public sealed class WonState : BaseGameState
    {
        private readonly TransitionService _transitionService;
        private readonly LevelUseCase _levelUseCase;
        private readonly EnergyUseCase _energyUseCase;

        public WonState(GameStateMachine stateMachine, GameContext context, TransitionService transitionService, LevelUseCase levelUseCase, EnergyUseCase energyUseCase) : base(stateMachine, context)
        {
            _levelUseCase = levelUseCase;
            _transitionService = transitionService;
            _energyUseCase = energyUseCase;
            stateMachine.Configure(GameState.Won)
                .OnEntryAsync(OnEntry, "WonState OnEntry");
        }

        private async UniTask OnEntry()
        {
            // AudioManager là optional: có thể chưa tồn tại trong EditMode test / scene không có audio.
            Context.IsWon = true;
            if (AudioManager.Instance != null)
            {
                AudioManager.FadeMainMusicOut(0.4f);
                AudioManager.PlaySound(LoopMasterAudioSounds.win_reward);
                AudioManager.PlaySound(LoopMasterAudioSounds.popper_cheer);
            }
            // await Context.GameplayPresenter.MoveOut();

            // 1. Thắng màn chơi: hồi lại 1 tim đã bị trừ trước đó
            if (_energyUseCase != null)
            {
                var energyModel = await _energyUseCase.GetEnergyModel();
                await _energyUseCase.AddEnergy(energyModel, 1);
            }
            Action action = () => Context.GameplayPresenter.MoveOut().Forget();
            var model = await _levelUseCase.GetModel();
            await _levelUseCase.IncreaseLevel(model);
            var winPresenter = await _transitionService.ShowWinGameModal(action);
            var claimTask = winPresenter.Claimed;
            await UniTask.WhenAll(claimTask);
            _transitionService.CloseAllPopup();

            bool isLevelBackToLobby = model.CurrentLevel.Value >= GameConfig.LEVEL_BACK_TO_LOBBY;
            if (!isLevelBackToLobby)
            {
                // 2. Cứ vào level mới thì trừ sẵn 1 tim
                if (_energyUseCase != null)
                {
                    var energyModel = await _energyUseCase.GetEnergyModel();
                    if (!energyModel.IsEmpty)
                    {
                        await _energyUseCase.SpendEnergy(energyModel, 1);
                        Context.OnRetry?.Invoke();
                    }
                    else
                    {
                        Context.OnBackToLobby?.Invoke();
                    }
                }
                else
                {
                    Context.OnRetry?.Invoke();
                }
            }
            else
            {
                Context.OnBackToLobby?.Invoke();
            }
        }
    }
}
