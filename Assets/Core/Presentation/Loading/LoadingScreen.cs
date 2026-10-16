using System;
using Core.Shared;
using Cysharp.Threading.Tasks;
using LitMotion;
using LitMotion.Extensions;
using MXEngine.MXEngine.MVP;
using UnityEngine;
using VContainer;
using VitalRouter;

namespace Core.Presentation.Loading
{
    public class LoadingScreen : Screen<LoadingViewState>
    {
        [SerializeField] private CanvasGroup loadingCanvasGroup;
        [SerializeField] private SerializableMotionSettings<float, NoOptions> loadSettings;
        [Inject] private ICommandPublisher _publisher;
        private ProgressReactiveProperty _progress;
        
        public override UniTask InitializeState(LoadingViewState state, Memory<object> args)
        {
            _progress = state.Progress;
            return UniTask.CompletedTask;
        }

        public async UniTask Loading()
        {
            await UniTask.Delay(TimeSpan.FromSeconds(loadSettings.Duration == 0f ? 1f : loadSettings.Duration), ignoreTimeScale: true);
            Debug.Log($"LoadingScreen {_progress.Value}");
        }
        // private UniTask CreateFillAnimation(float start, float end)
        // {
        //     var duration = (end - start) * loadSettings.Duration;
        //     return LMotion.Create(start, end, duration)
        //         .BindToFillAmount(progressFillerImage)
        //         .ToUniTask();
        // }
    }

    public class LoadingViewState : ViewState
    {
        public ProgressReactiveProperty Progress { get; set; } 
    }
}