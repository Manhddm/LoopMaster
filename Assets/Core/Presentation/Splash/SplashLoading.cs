using System;
using Core.Domain.Commands;
using Cysharp.Threading.Tasks;
using LitMotion;
using LitMotion.Extensions;
using UnityEngine;
using UnityEngine.SceneManagement;
using VContainer;
using VContainer.Unity;
using VitalRouter;

namespace Core.Presentation.Splash
{
    public class SplashLoading : MonoBehaviour
    {
        [SerializeField] private CanvasGroup loadingCanvasGroup;
        [SerializeField] private RectTransform contentGroup;
        // [SerializeField] private LifetimeScope appLifetimeScope;
        [SerializeField] private SplashLifetimeScope splashLifetimeScope;
        [Inject] private ICommandPublisher _publisher;

        private void Awake()
        {
            Application.targetFrameRate = 120;
            Input.multiTouchEnabled = true;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }
        private void Start()
        {
            LoadGamePlayScene().Forget();
        }
        private async UniTask LoadLifeTimeScope()
        {
            await UniTask.DelayFrame(1);
            // var instantiate = Instantiate(appLifetimeScope);
            // DontDestroyOnLoad(instantiate.gameObject);
            //instantiate.Build();
            await UniTask.DelayFrame(1);
            splashLifetimeScope.Build();
        }
        private async UniTask LoadGamePlayScene()
        {
            await LoadLifeTimeScope();
            var minimumWait = UniTask.Delay(TimeSpan.FromSeconds(1f));
            await UniTask.WhenAll(LoadSceneTask(), minimumWait);
            //AudioManager.PlayMusic(MusicType.Home);
            // await FillProgressToFull();
            //asyncOperation.allowSceneActivation = true;
            await _publisher.PublishAsync(new SceneReadyCommand());
            await UniTask.Delay(TimeSpan.FromSeconds(0.5f));
            await DoFade();
            Destroy(gameObject);
        }
        private UniTask DoFade()
        {
            contentGroup.gameObject.SetActive(false);
            return LMotion.Create(1f, 0f, 0.75f)
                .BindToAlpha(loadingCanvasGroup)
                .ToUniTask();
        }
        private async UniTask LoadSceneTask()
        {
            DontDestroyOnLoad(gameObject);
            var asyncOperation = SceneManager.LoadSceneAsync("LobbyScene", LoadSceneMode.Single);
            if (asyncOperation == null)
                throw new NullReferenceException();
            //asyncOperation.allowSceneActivation = false;
            await UniTask.Delay(TimeSpan.FromSeconds(1f));
            // await asyncOperation.ToUniTask(
            //     //new Progress<float>(UpdateProgress)
            // );
        }
    }
}