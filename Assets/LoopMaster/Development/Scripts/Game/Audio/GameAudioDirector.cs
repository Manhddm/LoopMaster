using System.Threading;
using Cysharp.Threading.Tasks;
using JSAM;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LoopMaster.Development.Scripts.Game.Audio
{
    /// <summary>
    /// Chọn BGM theo cảnh: Lobby/Splash dùng home_bgm, Gameplay dùng game_bgm.
    /// Gắn cùng GameObject với JSAM AudioManager để được DontDestroyOnLoad.
    /// Gameplay được load additive nên phải đếm scene thay vì dựa vào activeSceneChanged.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameAudioDirector : MonoBehaviour
    {
        [Header("Cấu hình")]
        [SerializeField] private string _gameplaySceneName = "Gameplay";
        [SerializeField] private float _fadeDuration = 0.5f;

        private int _gameplaySceneCount;
        private bool _subscribed;

        private void Start()
        {
            // AudioManager.Start nạp preloaded library; chờ xong mới phát nhạc để không mất tiếng.
            InitAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        private async UniTaskVoid InitAsync(CancellationToken ct)
        {
            await UniTask.WaitUntil(
                () => AudioManager.Instance != null && AudioManager.Instance.Initialized,
                cancellationToken: ct);

            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            _subscribed = true;

            RefreshGameplaySceneCount();
            PlayMusicForCurrentScenes();
        }

        private void OnDestroy()
        {
            if (!_subscribed) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == _gameplaySceneName)
            {
                _gameplaySceneCount++;
                PlayMusic(LoopMasterAudioMusic.game_bgm);
                return;
            }

            if (_gameplaySceneCount == 0) PlayMusic(LoopMasterAudioMusic.home_bgm);
        }

        private void OnSceneUnloaded(Scene scene)
        {
            if (scene.name != _gameplaySceneName) return;
            _gameplaySceneCount = Mathf.Max(0, _gameplaySceneCount - 1);
            if (_gameplaySceneCount == 0) PlayMusic(LoopMasterAudioMusic.home_bgm);
        }

        private void RefreshGameplaySceneCount()
        {
            _gameplaySceneCount = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                if (SceneManager.GetSceneAt(i).name == _gameplaySceneName) _gameplaySceneCount++;
            }
        }

        private void PlayMusicForCurrentScenes()
        {
            PlayMusic(_gameplaySceneCount > 0
                ? LoopMasterAudioMusic.game_bgm
                : LoopMasterAudioMusic.home_bgm);
        }

        private void PlayMusic(LoopMasterAudioMusic music)
        {
            if (AudioManager.IsMusicPlaying(music)) return;
            AudioManager.FadeMusicIn(music, _fadeDuration, true);
        }
    }
}
