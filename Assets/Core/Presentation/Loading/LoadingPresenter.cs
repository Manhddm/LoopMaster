using System;
using Core.Shared;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;

namespace Core.Presentation.Loading
{
    public class LoadingPresenter : ScreenPresenter<LoadingScreen, LoadingViewState>
    {
        private readonly ProgressReactiveProperty _progress;
        public LoadingPresenter(LoadingScreen view, ProgressReactiveProperty progress) : base(view)
        {
            _progress = progress;
        }

        protected override UniTask Initialize(Memory<object> args, LoadingViewState state, LoadingScreen view)
        {
            state.Progress = _progress;
            // AudioManager.PlaySound(SoundType._SFX_LoadingSound_Gameplay);
            return UniTask.CompletedTask;
        }
        
        public UniTask ShowLoadingTask()
        {
            return View.Loading();
        }
    }
}