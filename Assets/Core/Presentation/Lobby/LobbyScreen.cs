using System;
using Core.Presentation.Lobby.Navigators;
using Cysharp.Threading.Tasks;
using LitMotion;
using LitMotion.Extensions;
using MXEngine.MXEngine.GUIComponents.TabGroup;
using MXEngine.MXEngine.MVP;
using R3;
using UnityEngine;
using UnityEngine.UI;

namespace Core.Presentation.Lobby
{
    public sealed class LobbyScreen : Screen<LobbyViewState>
    {
        [SerializeField] private TabGroup lobbyTabGroup;
        [SerializeField] private Image selector;
        [SerializeField] private NavigatorView homeNavigatorView;
        [SerializeField] private NavigatorView shopNavigatorView;
        // [SerializeField] private RectTransform adPlaceHolder;

        public NavigatorView HomeNavigatorView => homeNavigatorView;
        public NavigatorView ShopNavigatorView => shopNavigatorView;

        public TabGroup LobbyTabGroup => lobbyTabGroup;

        public override UniTask InitializeState(LobbyViewState state, Memory<object> args)
        {
            // adPlaceHolder.gameObject.SetActive(false);
            state.SelectCommand
                .DistinctUntilChanged()
                .Subscribe(OnSwitchSelector)
                .AddTo(this);
            // state.EnableAdHolder.Subscribe(adPlaceHolder.gameObject.SetActive)
            //     .AddTo(this);
            return UniTask.CompletedTask;
        }

        private void OnSwitchSelector(NavigatorView navigatorView)
        {
            var duration = 0.15f;
            LMotion.Create(selector.transform.position.x, navigatorView.transform.position.x, duration)
                .WithEase(Ease.OutQuad)
                .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                .BindToPositionX(selector.transform);

            LMotion.Create(1, 0.65f, duration / 2f)
                .WithEase(Ease.InOutSine)
                .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                .WithLoops(2, LoopType.Flip)
                .BindToLocalScaleY(selector.transform);
        }
    }
}
