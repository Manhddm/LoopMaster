using System;
using System.Threading;
using Core.Presentation.Currency;
using Core.Utility;
using Cysharp.Threading.Tasks;
using LoopMaster.Development.Scripts.Util;
using MXEngine.MXEngine.MVP;
using R3;
using Spine.Unity;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Core.Presentation.EndGame.WinGame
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

        private Vector3 _cachedClaimPosition;
        private ReactiveCommand _preParticleDone;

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
            ApplyUnscaledTime();
            base.Awake();
        }

        /// <summary>
        /// Popup phải chạy độc lập Time.timeScale (pause / slowdown), nên ép Spine và particle
        /// dùng unscaled time thay vì sửa serialized value trên từng prefab.
        /// </summary>
        private void ApplyUnscaledTime()
        {
            if (skeletonGraphic != null)
            {
                skeletonGraphic.UnscaledTime = true;
            }
            if (coinsSpine != null)
            {
                coinsSpine.UnscaledTime = true;
            }

            var particles = GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < particles.Length; i++)
            {
                var main = particles[i].main;
                main.useUnscaledTime = true;
            }
        }

        public override UniTask InitializeState(WinGameState state, Memory<object> args)
        {
            _preParticleDone = state.PreParticleDone;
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
            _preParticleDone.Execute(Unit.Default);
            await UniTask.Delay(TimeSpan.FromSeconds(duration), ignoreTimeScale: true, cancellationToken: token);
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

        /// <summary>
        /// Ẩn toàn bộ content UI (nút bấm, rương, logo Spine, progress...), chỉ giữ lại doneParticle tiếp tục bắn pháo hoa.
        /// </summary>
        public void HideContentOnClaim()
        {
            if (_cachedClaimPosition == Vector3.zero)
            {
                GetRewardClaimWorldPosition(false);
            }

            if (claimButton != null) claimButton.interactable = false;
            if (claimAdsButton != null) claimAdsButton.interactable = false;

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

            if (coinShineParticle != null)
            {
                coinShineParticle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                coinShineParticle.gameObject.SetActive(false);
            }

            if (coinSparkParticle != null)
            {
                coinSparkParticle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                coinSparkParticle.gameObject.SetActive(false);
            }

            if (preWinParticles != null)
            {
                foreach (var p in preWinParticles)
                {
                    if (p != null)
                    {
                        p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                        p.gameObject.SetActive(false);
                    }
                }
            }

            if (doneParticle != null)
            {
                doneParticle.gameObject.SetActive(true);
                if (!doneParticle.isPlaying)
                {
                    doneParticle.Play();
                }
            }
        }

        public Vector3 GetRewardClaimWorldPosition(bool isDouble)
        {
            if (coinsSpine != null && coinsSpine.gameObject.activeInHierarchy)
            {
                _cachedClaimPosition = coinsSpine.transform.position;
                return _cachedClaimPosition;
            }
            if (isDouble && claimAdsButton != null && claimAdsButton.gameObject.activeInHierarchy)
            {
                _cachedClaimPosition = claimAdsButton.transform.position;
                return _cachedClaimPosition;
            }
            if (claimButton != null && claimButton.gameObject.activeInHierarchy)
            {
                _cachedClaimPosition = claimButton.transform.position;
                return _cachedClaimPosition;
            }
            if (_cachedClaimPosition != Vector3.zero)
            {
                return _cachedClaimPosition;
            }
            return transform.position;
        }
    }

    public class WinGameState : ViewState
    {
        public ReactiveCommand PreParticleDone { get; } = new ReactiveCommand();
        public ReactiveCommand Claim { get; } = new ReactiveCommand();
        public ReactiveCommand ClaimAds { get; } = new ReactiveCommand();
    }
}
