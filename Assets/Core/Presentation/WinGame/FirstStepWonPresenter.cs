using System;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;

namespace Core.Presentation.WinGame
{
    public sealed class FirstStepWonPresenter : ActivityPresenter<FirstStepWonActivity, FirstStepWonState>
    {
        public FirstStepWonPresenter(FirstStepWonActivity view) : base(view)
        {
        }

        protected override void DidEnter(Memory<object> args, FirstStepWonState state, FirstStepWonActivity view)
        {
            view.PlayCelebrationAsync().Forget();
        }

        protected override UniTask WillExit(Memory<object> args, FirstStepWonState state, FirstStepWonActivity view)
        {
            view.StopCelebration();
            return UniTask.CompletedTask;
        }

        protected override UniTask Cleanup(Memory<object> args, FirstStepWonState state, FirstStepWonActivity view)
        {
            view.StopCelebration();
            return UniTask.CompletedTask;
        }
    }
}
