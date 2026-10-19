using System;
using Core.Presentation.Currency;
using Core.Utility;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Core.Presentation.Lobby.Home
{
    public sealed class HomeSheet : Sheet<HomeViewState>
    {
        [SerializeField] private UnityEngine.UI.Button playButton;
        [SerializeField] private UnityEngine.UI.Button settingsButton;
        [SerializeField] private TMP_Text levelText;
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private UnityEngine.UI.Button closeSettingsButton;
        [SerializeField] private CurrencyView currencyView;

        public CurrencyView CurrencyView => currencyView;

        public override UniTask InitializeState(HomeViewState state, Memory<object> args)
        {
            state.Level.Subscribe(levelText, static (x, text) =>
            {
                if (text != null) text.text = $"Level {x}";
            }).AddTo(this);
            playButton.SubscribeToThrottleCommand(state.Play).AddTo(this);
            settingsButton.OnClickAsObservable().Subscribe(_ => settingsPanel.SetActive(true)).AddTo(this);
            closeSettingsButton.OnClickAsObservable().Subscribe(_ => settingsPanel.SetActive(false)).AddTo(this);
            settingsPanel.SetActive(false);
            return UniTask.CompletedTask;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
        }
    }
}
