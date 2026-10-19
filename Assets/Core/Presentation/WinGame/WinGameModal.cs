using System;
using System.Collections.Generic;
using System.Threading;
using Core.Presentation.Currency;
using Core.Utility;
using Cysharp.Threading.Tasks;
using LitMotion;
using LitMotion.Extensions;
using LoopMaster.Development.Scripts.Util;
using MXEngine.MXEngine.MVP;
using R3;
using Spine.Unity;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Core.Presentation.WinGame
{
    public class WinGameModal : Modal<WinGameState>
    {
        [Header("Hiệu Ứng Pháo Hoa & Spine")]
        [SerializeField] private ParticleSystem[] preWinParticles;
        [SerializeField] private ParticleSystem doneParticle;
        [SerializeField] private SkeletonGraphic skeletonGraphic;
        [SerializeField] private SkeletonGraphic coinsSpine;
        [SerializeField] private ParticleSystem coinShineParticle;
        [SerializeField] private ParticleSystem coinSparkParticle;

        [Header("Giao Diện & Nút Bấm")]
        [SerializeField] private Image backgroundImage;
        [SerializeField] private GameObject content;
        [SerializeField] private Button claimButton;
        [SerializeField] private Button claimAdsButton;
        [SerializeField] private TMP_Text claimAmountText;
        [SerializeField] private TMP_Text claimAdsAmountText;

        [Header("Nhận Thưởng Currency & FlyCoin")]
        [SerializeField] private CurrencyView currencyView;
        [SerializeField] private FlyCoin flyCoinPrefab;
        [SerializeField, Min(1)] private int normalFlyCoinCount = 10;
        [SerializeField, Min(1)] private int doubleFlyCoinCount = 15;
        [SerializeField, Min(10f)] private float scatterRadius = 110f;
        [SerializeField, Min(0.05f)] private float scatterDuration = 0.22f;
        [SerializeField, Min(0.1f)] private float flyToHudDuration = 0.45f;
        [SerializeField, Min(0.01f)] private float coinStaggerDelay = 0.04f;

        private readonly List<FlyCoin> _coinPool = new();

        public CurrencyView CurrencyView => currencyView;

        protected override void Awake()
        {
            if (content != null)
            {
                content.SetActive(false);
            }
            if (skeletonGraphic != null)
            {
                skeletonGraphic.gameObject.SetActive(false);
            }
            if (coinsSpine != null)
            {
                coinsSpine.gameObject.SetActive(false);
            }
            base.Awake();
        }

        public override UniTask InitializeState(WinGameState state, Memory<object> args)
        {
            if (claimButton != null)
            {
                claimButton.interactable = true;
                claimButton.SubscribeToThrottleCommand(state.Claim).AddTo(this);
            }
            if (claimAdsButton != null)
            {
                claimAdsButton.interactable = true;
                claimAdsButton.SubscribeToThrottleCommand(state.ClaimAds).AddTo(this);
            }
            if (claimAmountText != null)
            {
                claimAmountText.text = $"+{GameConfig.WIN_COIN_REWARD}";
            }
            if (claimAdsAmountText != null)
            {
                claimAdsAmountText.text = $"+{GameConfig.WIN_COIN_REWARD * 2}";
            }
            return UniTask.CompletedTask;
        }

        public async UniTask PlayCelebration()
        {
            CancellationToken token = this.GetCancellationTokenOnDestroy();
            if (backgroundImage != null)
            {
                backgroundImage.enabled = false;
            }
            float duration = 0.5f;
            if (preWinParticles != null)
            {
                foreach (var particle in preWinParticles)
                {
                    if (particle != null)
                    {
                        particle.gameObject.SetActive(true);
                    }
                }
            }
            await UniTask.Delay(TimeSpan.FromSeconds(duration), cancellationToken: token);
            if (backgroundImage != null)
            {
                backgroundImage.enabled = true;
            }
            if (skeletonGraphic != null)
            {
                skeletonGraphic.gameObject.SetActive(true);
                if (doneParticle != null)
                {
                    doneParticle.Play();
                }
                var trackEntry = skeletonGraphic.AnimationState.SetAnimation(0, "animation", false);
                trackEntry.Event += (entry, e) =>
                {
                    if (e.Data.Name == "well_done")
                    {
                        EnableContent();
                    }
                };
            }
            else
            {
                EnableContent();
            }
        }

        public void EnableContent()
        {
            if (content != null)
            {
                content.SetActive(true);
            }
            if (coinsSpine != null)
            {
                coinsSpine.gameObject.SetActive(true);
                if (coinsSpine.AnimationState != null)
                {
                    coinsSpine.AnimationState.SetAnimation(0, "open", false);
                    coinsSpine.AnimationState.AddAnimation(0, "idle", true, 0f);
                }
            }
            if (coinShineParticle != null)
            {
                coinShineParticle.Play(true);
            }
            if (coinSparkParticle != null)
            {
                coinSparkParticle.Play(true);
            }
        }

        public async UniTask PlayClaimCoinAnimationAsync(bool isDouble, CancellationToken token)
        {
            if (claimButton != null) claimButton.interactable = false;
            if (claimAdsButton != null) claimAdsButton.interactable = false;

            if (coinsSpine != null && coinsSpine.gameObject.activeInHierarchy && coinsSpine.AnimationState != null)
            {
                coinsSpine.AnimationState.SetAnimation(0, isDouble ? "claim_double" : "claim_direct", false);
            }

            if (flyCoinPrefab == null || currencyView == null)
            {
                if (currencyView != null)
                {
                    await currencyView.UpdateCurrentAmountAsync(0.5f);
                }
                return;
            }

            Transform sourceTr = isDouble
                ? (claimAdsButton != null ? claimAdsButton.transform : transform)
                : (claimButton != null ? claimButton.transform : transform);
            if (coinsSpine != null && coinsSpine.gameObject.activeInHierarchy)
            {
                sourceTr = coinsSpine.transform;
            }

            Vector3 startWorldPos = sourceTr.position;
            Transform targetTr = currencyView.IconTransform;
            int count = isDouble ? doubleFlyCoinCount : normalFlyCoinCount;

            EnsureCoinPool(count);

            var tasks = new List<UniTask>(count + 1);
            bool firstImpacted = false;

            for (int i = 0; i < count; i++)
            {
                FlyCoin coin = _coinPool[i];
                int coinIndex = i;
                tasks.Add(AnimateSingleCoinAsync(coin, coinIndex, count, startWorldPos, targetTr, () =>
                {
                    currencyView.PlayReceiveImpact();
                    if (!firstImpacted)
                    {
                        firstImpacted = true;
                        tasks.Add(currencyView.UpdateCurrentAmountAsync(0.55f));
                    }
                }, token));
            }

            await UniTask.WhenAll(tasks);
            await UniTask.Delay(TimeSpan.FromSeconds(0.25f), ignoreTimeScale: true, cancellationToken: token);
        }

        private void EnsureCoinPool(int requiredCount)
        {
            while (_coinPool.Count < requiredCount)
            {
                FlyCoin instance = Instantiate(flyCoinPrefab, transform);
                instance.gameObject.SetActive(false);
                _coinPool.Add(instance);
            }
        }

        private async UniTask AnimateSingleCoinAsync(
            FlyCoin coin,
            int index,
            int totalCount,
            Vector3 startWorldPos,
            Transform targetTr,
            Action onImpact,
            CancellationToken token)
        {
            if (coin == null)
                return;

            await coin.PlayFlyToTargetAsync(startWorldPos, targetTr, index, totalCount, onImpact, token);
        }
    }

    public class WinGameState : ViewState
    {
        public ReactiveCommand Play { get; } = new ReactiveCommand();
        public ReactiveCommand Claim { get; } = new ReactiveCommand();
        public ReactiveCommand ClaimAds { get; } = new ReactiveCommand();
    }
}