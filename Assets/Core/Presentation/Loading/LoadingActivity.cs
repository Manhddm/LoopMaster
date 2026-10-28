using System;
using System.Threading;
using Core.Utility;
using Cysharp.Threading.Tasks;
using LitMotion;
using LitMotion.Extensions;
using MXEngine.MXEngine.MVP;
using UnityEngine;
using VContainer;
using VitalRouter;

namespace Core.Presentation.Loading
{
    public class LoadingActivity : Activity<LoadingViewState>
    {
        [Header("Tham Chiếu UI")]
        [SerializeField] private CanvasGroup loadingCanvasGroup;

        [Header("Cấu Hình Loading")]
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
            CancellationToken token = this.GetCancellationTokenOnDestroy();
            float duration = loadSettings.Duration <= 0f ? 1f : loadSettings.Duration;

            await UniTask.Delay(TimeSpan.FromSeconds(duration), ignoreTimeScale: true, cancellationToken: token);

            if (_progress != null)
            {
                Debug.Log($"LoadingActivity {_progress.Value}");
            }
        }
    }

    public class LoadingViewState : ViewState
    {
        public ProgressReactiveProperty Progress { get; set; }
    }
}