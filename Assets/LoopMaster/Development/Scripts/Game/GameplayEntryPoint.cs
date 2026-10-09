using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LoopMaster.Development.Scripts.Command;
using LoopMaster.Development.Scripts.Game.GameFMS;
using UnityEngine;
using UnityEngine.EventSystems;
using VContainer;
using VitalRouter;

namespace LoopMaster.Development.Scripts.Game
{
    [Routes]
    public partial class GameplayEntryPoint : MonoBehaviour, IDisposable
    {
        [SerializeField] private int level = 1;
        [SerializeField] private EventSystem eventSystem;
        [SerializeField] private Canvas canvas;
        [SerializeField] private AudioListener audioListener;
        private GameStateController _controller;
        private readonly CancellationTokenSource _lifetime = new();
        private bool _playTest, _disposed;

        [Inject] public void Construct(GameStateController controller) => _controller = controller;

        public void ActiveBootLoader(bool isActive)
        {
            _playTest = isActive;
            if (audioListener != null) audioListener.enabled = isActive;
            if (eventSystem != null) eventSystem.gameObject.SetActive(isActive);
            if (canvas != null) canvas.gameObject.SetActive(isActive);
        }

        [Route]
        private async UniTask On(SceneReadyCommand command)
        {
            if (_disposed || !_playTest) return;
            await _controller.LoadLevelAsync(Math.Max(1, level), _lifetime.Token);
        }

        // UnityEvents and UI buttons can call these without knowing the FSM or session.
        public void Retry() { if (!_disposed) _controller.RetryAsync(_lifetime.Token).Forget(Debug.LogException); }
        public void Next() { if (!_disposed) _controller.NextAsync(_lifetime.Token).Forget(Debug.LogException); }
        public void Pause() { if (!_disposed) _controller.PauseAsync().Forget(Debug.LogException); }
        public void Resume() { if (!_disposed) _controller.ResumeAsync().Forget(Debug.LogException); }
        public void Exit() { if (!_disposed) _controller.ExitAsync().Forget(Debug.LogException); }

        private void OnDestroy() => Dispose();
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            UnmapRoutes();
            _lifetime.Cancel();
            _lifetime.Dispose();
        }
    }
}
