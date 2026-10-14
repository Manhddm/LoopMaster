using System;
using Core.Shared;
using Cysharp.Threading.Tasks;
using LoopMaster.Development.Scripts.Game;
using R3;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;

namespace LoopMaster.Development.Scripts.Lobby
{
    public sealed class LobbyEntryPoint : MonoBehaviour
    {
        [SerializeField, Min(1)] private int currentLevel = 1;
        [SerializeField] private Camera lobbyCamera;
        [Inject] private TransitionService _transition;
        private DisposableBag _subscriptions;
        private bool _busy;

        private void Start() => ShowLobbyAsync().Forget(Debug.LogException);

        private async UniTask ShowLobbyAsync()
        {
            await UniTask.WaitUntil(() => _transition.IsInitialized, cancellationToken: destroyCancellationToken);
            lobbyCamera.gameObject.SetActive(true);
            _transition.RootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _transition.RootCanvas.worldCamera = null;
            var presenter = await _transition.ShowLobbyScreen(currentLevel);
            _subscriptions.Dispose();
            _subscriptions = default;
            presenter.Play.Subscribe(_ => LoadGameplayAsync().Forget(Debug.LogException)).AddTo(ref _subscriptions);
        }

        public async UniTask LoadGameplayAsync()
        {
            if (_busy || _transition.IsScreenInTransition) return;
            _busy = true;
            try
            {
                Time.timeScale = 1;
                var existing = SceneManager.GetSceneByName("Gameplay");
                if (existing.isLoaded) await SceneManager.UnloadSceneAsync(existing);
                await SceneManager.LoadSceneAsync("Gameplay", LoadSceneMode.Additive);
                var scene = SceneManager.GetSceneByName("Gameplay");
                GameplayEntryPoint entry = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    entry = root.GetComponentInChildren<GameplayEntryPoint>(true);
                    if (entry != null) break;
                }
                if (entry == null) throw new InvalidOperationException("GameplayEntryPoint is missing in Gameplay.");
                lobbyCamera.gameObject.SetActive(false);
                await entry.StartLevelAsync(currentLevel,
                    () => ReturnToLobbyAsync().Forget(Debug.LogException),
                    () => LoadGameplayAsync().Forget(Debug.LogException));
            }
            catch
            {
                var failed = SceneManager.GetSceneByName("Gameplay");
                if (failed.isLoaded) await SceneManager.UnloadSceneAsync(failed);
                await ShowLobbyAsync();
                throw;
            }
            finally { _busy = false; }
        }

        public async UniTask ReturnToLobbyAsync()
        {
            if (_busy) return;
            _busy = true;
            try
            {
                Time.timeScale = 1;
                await UniTask.WaitWhile(() => _transition.IsScreenInTransition, cancellationToken: destroyCancellationToken);
                _transition.CloseAllPopup();
                // Restore the UI camera before unloading its previous owner.
                _transition.RootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _transition.RootCanvas.worldCamera = null;
                var scene = SceneManager.GetSceneByName("Gameplay");
                if (scene.isLoaded) await SceneManager.UnloadSceneAsync(scene);
                await ShowLobbyAsync();
            }
            finally { _busy = false; }
        }

        private void OnDestroy() => _subscriptions.Dispose();
    }
}
