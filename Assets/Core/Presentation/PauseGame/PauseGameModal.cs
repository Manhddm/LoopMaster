using System;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;
using R3;
using UnityEngine;
using UnityEngine.UI;

namespace Core.Presentation.PauseGame
{
    public class PauseGameModal : Modal<PauseGameState>
    {
        [Header("Buttons")]
        [SerializeField] private Button closeButton;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button quitButton;
        
        private DisposableBag _bag;
        public override UniTask InitializeState(PauseGameState state, Memory<object> args)
        {
            closeButton.OnClickAsObservable().Subscribe(_ => state.CloseCommand.Execute(_)).AddTo(ref _bag);
            resumeButton.OnClickAsObservable().Subscribe(_ => state.ResumeCommand.Execute(_)).AddTo(ref _bag);
            restartButton.OnClickAsObservable().Subscribe(_ => state.RestartCommand.Execute(_)).AddTo(ref _bag);
            quitButton.OnClickAsObservable().Subscribe(_ => state.QuitCommand.Execute(_)).AddTo(ref _bag);
            return UniTask.CompletedTask;
        }

        protected override void OnDestroy()
        {
            _bag.Dispose();
            base.OnDestroy();
        }
    }
}