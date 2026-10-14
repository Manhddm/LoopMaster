using System;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;
using R3;

namespace Core.Presentation.PauseGame
{
    public class PauseGamePresenter : ModalPresenter<PauseGameModal, PauseGameState>
    {
        public UniTask CloseTask => CloseCommand.AsSystemObservable().ToUniTask(true);
        public UniTask ResumeTask => ResumeCommand.AsSystemObservable().ToUniTask(true);
        public UniTask RestartTask => RestartCommand.AsSystemObservable().ToUniTask(true);
        public UniTask QuitTask => QuitGameCommand.AsSystemObservable().ToUniTask(true);
        
        public ReactiveCommand<Unit> QuitGameCommand { get; } = new ReactiveCommand();
        public ReactiveCommand<Unit> ResumeCommand { get; } = new ReactiveCommand();
        public ReactiveCommand<Unit> RestartCommand { get; } = new ReactiveCommand();
        public ReactiveCommand<Unit> CloseCommand { get; } = new ReactiveCommand();
        private DisposableBag _bag;

        public PauseGamePresenter(PauseGameModal view) : base(view)
        {
        }

        protected override UniTask Initialize(Memory<object> args, PauseGameState state, PauseGameModal view)
        {
            state.CloseCommand.Subscribe(x => CloseCommand.Execute(x)).AddTo(ref _bag);
            state.ResumeCommand.Subscribe(x => ResumeCommand.Execute(x)).AddTo(ref _bag);
            state.RestartCommand.Subscribe(x => RestartCommand.Execute(x)).AddTo(ref _bag);
            state.QuitCommand.Subscribe(x => QuitGameCommand.Execute(x)).AddTo(ref _bag);
            return UniTask.CompletedTask;
        }

        protected override void Dispose(PauseGameState state, PauseGameModal view)
        {
            _bag.Dispose();
            base.Dispose(state, view);
        }
    }
}