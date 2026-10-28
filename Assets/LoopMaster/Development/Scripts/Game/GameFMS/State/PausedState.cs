using Core.Presentation.PauseGame;
using Core.Presentation.Shared;
using Core.UseCase.Energy;
using Cysharp.Threading.Tasks;
using LoopMaster.Core.Domain;
using LoopMaster.Development.Scripts.Input;
using UnityEngine;

namespace LoopMaster.Development.Scripts.Game.GameFMS.State
{
    public sealed class PausedState : BaseGameState
    {
        private readonly TransitionService _transitionService;
        private readonly ITouch _touch;
        private readonly EnergyUseCase _energyUseCase;
        private GameState _sourceState;

        public PausedState(GameStateMachine stateMachine, GameContext context, TransitionService transitionService, ITouch touch, EnergyUseCase energyUseCase) : base(stateMachine, context)
        {
            _transitionService = transitionService;
            _touch = touch;
            _energyUseCase = energyUseCase;
            stateMachine.Configure(GameState.Paused)
                .OnEntry(transition => OnEntry(transition).Forget())
                .OnExit(OnExit)
                .PermitDynamic(GameCommand.Resume, SourceStateSelector);
        }

        private GameState SourceStateSelector()
        {
            return _sourceState;
        }

        private async UniTask OnEntry(GameStateMachine.Transition transition)
        {
            Time.timeScale = 0f;
            _touch.IsActive = false;
            _sourceState = transition.Source;
            var pauseGamePresenter = await _transitionService.ShowPauseGameModal();
            var closeTask = pauseGamePresenter.CloseTask;
            var resumeTask = pauseGamePresenter.ResumeTask;
            var restartTask = pauseGamePresenter.RestartTask;
            var quitTask = pauseGamePresenter.QuitTask;
            var index = await UniTask.WhenAny(closeTask, resumeTask, restartTask, quitTask);
            await _transitionService.ClosePopup();
            switch (index)
            {
                case 0:
                case 1:
                    StateMachine.Fire(GameCommand.Resume);
                    break;
                case 2:
                    Time.timeScale = 1f;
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
                    break;
                case 3:
                    Time.timeScale = 1f;
                    Context.OnBackToLobby?.Invoke();
                    break;
            }
        }

        private void OnExit()
        {
            Time.timeScale = 1f;
        }
    }
}
