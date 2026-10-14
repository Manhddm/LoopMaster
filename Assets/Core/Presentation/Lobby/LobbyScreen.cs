using System;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;
using R3;
using UnityEngine;

namespace Core.Presentation.Lobby
{
    public sealed class LobbyScreen : Screen<LobbyViewState>
    {
        [SerializeField] private LobbyTabGroup tabGroup;
        [SerializeField] private UnityEngine.UI.Button homeButton;
        [SerializeField] private UnityEngine.UI.Button shopButton;
        [SerializeField] private RectTransform selector;
        private DisposableBag _subscriptions;
        public LobbyTabGroup TabGroup => tabGroup;
        public override UniTask InitializeState(LobbyViewState state, Memory<object> args)
        {
            homeButton.OnClickAsObservable().Subscribe(_ => state.SelectTab.Execute(1)).AddTo(ref _subscriptions);
            shopButton.OnClickAsObservable().Subscribe(_ => state.SelectTab.Execute(0)).AddTo(ref _subscriptions);
            state.SelectedTab.Subscribe(index =>
            {
                selector.anchorMin = new Vector2(index * 0.5f, 0);
                selector.anchorMax = new Vector2((index + 1) * 0.5f, 1);
                selector.offsetMin = selector.offsetMax = Vector2.zero;
            }).AddTo(ref _subscriptions);
            return UniTask.CompletedTask;
        }
        protected override void OnDestroy()
        {
            _subscriptions.Dispose();
            base.OnDestroy();
        }
    }
}
