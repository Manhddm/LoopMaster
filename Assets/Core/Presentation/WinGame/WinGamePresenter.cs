using System;
using Core.Utility;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;
using R3;

namespace Core.Presentation.WinGame
{
    public class WinGamePresenter : ModalPresenter<WinGameModal, WinGameState>
    {
        public ReactiveCommand Play { get; } = new ReactiveCommand();
        private ReactiveCommand _claimed = new ReactiveCommand();
        private DisposableBag _bag;
        public UniTask Claimed => _claimed.AsSystemObservable().ToUniTask(true);
        public WinGamePresenter(WinGameModal view) : base(view)
        {
        }

        protected override UniTask Initialize(Memory<object> args, WinGameState state, WinGameModal view)
        {
            state.Claim.SubscribeToCommand(_claimed);
            return UniTask.CompletedTask;
        }

        protected override void DidPushEnter(Memory<object> args, WinGameState state, WinGameModal view)
        {
            view.PlayCelebration();
            base.DidPushEnter(args, state, view);
        }
    }
}