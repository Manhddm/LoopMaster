using System.Threading;
using Core.DI;
using Core.UseCase.Setting;
using Cysharp.Threading.Tasks;
using JSAM;
using R3;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;
using VContainer.Unity;

namespace LoopMaster.Development.Scripts.Game.Audio
{
    /// <summary>
    /// Chọn BGM theo cảnh: Lobby/Splash dùng home_bgm, Gameplay dùng game_bgm,
    /// đồng thời đồng bộ trạng thái mute của JSAM AudioManager theo ISettingService / PlayerPrefs.
    /// Gắn cùng GameObject với JSAM AudioManager để được DontDestroyOnLoad.
    /// Gameplay được load additive nên phải đếm scene thay vì dựa vào activeSceneChanged.
    /// </summary>
    [DefaultExecutionOrder(2)]
    [DisallowMultipleComponent]
    public sealed class GameAudioDirector : MonoBehaviour
    {
        private const string MusicPlayerPrefsKey = "Setting_Music";
        private const string SoundPlayerPrefsKey = "Setting_Sound";

        [Header("Cấu hình")]
        [SerializeField] private string _gameplaySceneName = "Gameplay";
        [SerializeField] private float _fadeDuration = 0.5f;

        private ISettingService _settingService;
        private DisposableBag _bag;
        private int _gameplaySceneCount;
        private bool _subscribed;

        [Inject]
        public void Construct(ISettingService settingService)
        {
            _settingService = settingService;
        }

        private void Start()
        {
            // AudioManager.Start nạp preloaded library; chờ xong mới đồng bộ mute và phát nhạc.
            InitAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        private async UniTaskVoid InitAsync(CancellationToken ct)
        {
            await UniTask.WaitUntil(
                () => AudioManager.Instance != null && AudioManager.Instance.Initialized,
                cancellationToken: ct);

            BindAudioSettings();

            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            _subscribed = true;

            RefreshGameplaySceneCount();
            PlayMusicForCurrentScenes();
        }

        private void BindAudioSettings()
        {
            if (_settingService == null)
            {
                var appScope = LifetimeScope.Find<AppLifetimeScope>();
                if (appScope != null)
                {
                    if (appScope.Container == null) appScope.Build();
                    _settingService = appScope.Container.Resolve<ISettingService>();
                }
            }

            if (_settingService != null)
            {
                // R3 ReactiveProperty phát ngay giá trị hiện tại khi Subscribe (đồng bộ lúc boot ở Splash)
                // và cập nhật mỗi khi người chơi bật/tắt trong SettingModal.
                _settingService.IsMusicOn
                    .Subscribe(value =>
                    {
                        if (AudioManager.Instance != null) AudioManager.MusicMuted = !value;
                    })
                    .AddTo(ref _bag);

                _settingService.IsSoundOn
                    .Subscribe(value =>
                    {
                        if (AudioManager.Instance != null) AudioManager.SoundMuted = !value;
                    })
                    .AddTo(ref _bag);
                return;
            }

            // Fallback khi chạy scene độc lập không có AppLifetimeScope: đồng bộ trực tiếp từ PlayerPrefs.
            AudioManager.MusicMuted = PlayerPrefs.GetInt(MusicPlayerPrefsKey, 1) == 0;
            AudioManager.SoundMuted = PlayerPrefs.GetInt(SoundPlayerPrefsKey, 1) == 0;
        }

        private void OnDestroy()
        {
            _bag.Dispose();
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
