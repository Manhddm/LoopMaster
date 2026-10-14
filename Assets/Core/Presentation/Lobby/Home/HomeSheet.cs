using System;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;
using R3;
using TMPro;
using UnityEngine;

namespace Core.Presentation.Lobby.Home
{
    public sealed class HomeSheet : Sheet<HomeViewState>
    {
        [SerializeField] private UnityEngine.UI.Button playButton;
        [SerializeField] private UnityEngine.UI.Button settingsButton;
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private UnityEngine.UI.Button closeSettingsButton;
        private DisposableBag _subscriptions;

        public override UniTask InitializeState(HomeViewState state, Memory<object> args)
        {
            levelText.SetText("LEVEL {0}", state.Level);
            playButton.OnClickAsObservable().Subscribe(_ => state.Play.Execute(Unit.Default)).AddTo(ref _subscriptions);
            settingsButton.OnClickAsObservable().Subscribe(_ => settingsPanel.SetActive(true)).AddTo(ref _subscriptions);
            closeSettingsButton.OnClickAsObservable().Subscribe(_ => settingsPanel.SetActive(false)).AddTo(ref _subscriptions);
            settingsPanel.SetActive(false);
            return UniTask.CompletedTask;
        }

        protected override void OnDestroy()
        {
            _subscriptions.Dispose();
            base.OnDestroy();
        }
    }
}
