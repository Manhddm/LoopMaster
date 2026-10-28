using System;
using Core.Presentation.EndGame.WinGame;
using Core.Utility;
using Cysharp.Threading.Tasks;
using LitMotion.Animation;
using MXEngine.MXEngine.MVP;
using R3;
using Spine.Unity;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Core.Presentation.EndGame.LoseGame
{
    public class LoseGameModal : Modal<LoseGameViewState>
    {
        [SerializeField] private Button watchAdsButton;
        [SerializeField] private Button spendGoldButton;
        [SerializeField] private Button closeButton;
        // [SerializeField] private CanvasGroup continueButtonGroup;
        // [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private RectTransform losePanel;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private TMP_Text textCoinRevive;

        // [SerializeField] private LitMotionAnimation changeContentMotion;
        [SerializeField] private SkeletonGraphic skeletonGraphic;
        [SerializeField] private RectTransform contentHeart;
        [SerializeField] private RectTransform contentExtraSlot;
        //[SerializeField] private BundleShopItem bundleShopItem;

        private DisposableBag _bag;
        private bool _isShowContentHeart;

        protected override void Awake()
        {
            // Popup phải chạy độc lập Time.timeScale (pause / slowdown),
            // nên ép Spine dùng unscaled time thay vì sửa prefab.
            if (skeletonGraphic != null)
            {
                skeletonGraphic.UnscaledTime = true;
            }
            base.Awake();
        }

        public override UniTask InitializeState(LoseGameViewState state, Memory<object> args)
        {
            contentExtraSlot.gameObject.SetActive(true);
            contentHeart.gameObject.SetActive(false);
            //bundleShopItem.Initialize(state.ReviveBundleMetadata);

            watchAdsButton.SubscribeToThrottleCommand(state.WatchAdsCommand)
                .AddTo(ref _bag);
            spendGoldButton.SubscribeToThrottleCommand(state.SpendGoldCommand)
                .AddTo(ref _bag);
            closeButton.SubscribeToThrottleCommand(state.CloseCommand)
                .AddTo(ref _bag);
            /*
            ShopItem.PurchaseCommand.SubscribeToCommand(state.PurchaseBundleCommand)
                          .AddTo(ref _bag);
                          */
            state.ReviveGoldAmount
                .SubscribeToText(textCoinRevive)
                .AddTo(ref _bag);
            /*state.ReviveTime
                .SubscribeToText(descriptionText, SetDescription)
                .AddTo(ref _bag);*/
            // state.EnableContinueGroup
            //     .Subscribe(continueButtonGroup, static (isEnable, group) => group.interactable = isEnable)
            //     .AddTo(ref _bag);
            state.CanShowWatchAdsButton
                .Subscribe(ShowWatchAds)
                .AddTo(ref _bag);

            return UniTask.CompletedTask;
        }

        private string SetDescription(float seconds)
        {
            // return $"Get <color=#FFF282>{Mathf.CeilToInt(seconds)} seconds</color> additional time!";
            return "Get 8 extra balls to clear the box";
        }

        public void ShowWatchAds(bool haveEnoughGold)
        {
            watchAdsButton.gameObject.SetActive(haveEnoughGold);
        }

        public async UniTask PlayChangeContent()
        {
            contentExtraSlot.gameObject.SetActive(false);
            contentHeart.gameObject.SetActive(true);
            var trackEntry = skeletonGraphic.AnimationState.SetAnimation(0, "entrance", false);
            await UniTask.WaitUntil(() => trackEntry.IsComplete, PlayerLoopTiming.Update, this.GetCancellationTokenOnDestroy());
            skeletonGraphic.AnimationState.SetAnimation(0, "idle", true);

        }

        public void ShowPanel(bool isShow)
        {
            losePanel.gameObject.SetActive(isShow);
        }
    }
}