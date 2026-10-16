using System;
using System.Threading;
using System.Threading.Tasks;
using Core.Utility;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;
using R3;
using Spine.Unity;
using UnityEngine;
using UnityEngine.UI;
namespace Core.Presentation.WinGame
{
    public class WinGameModal : Modal<WinGameState>
    {
        [SerializeField] private ParticleSystem[] preWinParticles;
        [SerializeField] private ParticleSystem doneParticle;
        [SerializeField] private SkeletonGraphic skeletonGraphic;
        [SerializeField] private Image backgroundImage;
        [SerializeField] private GameObject content;
        [SerializeField] private Button claimButton;
        [SerializeField] private Button claimAdsButton;
        protected override void Awake()
        {
            content.SetActive(false);
            skeletonGraphic.gameObject.SetActive(false);
            base.Awake();
        }

        public override UniTask InitializeState(WinGameState state, Memory<object> args)
        {
            claimButton.SubscribeToThrottleCommand(state.Claim).AddTo(this);
            claimAdsButton.SubscribeToThrottleCommand(state.ClaimAds).AddTo(this);
            return UniTask.CompletedTask;
        }
        public async UniTask PlayCelebration()
        {
            backgroundImage.enabled = false;
            float duration = 0.5f;
            foreach (var particle in preWinParticles)
            {
                particle.gameObject.SetActive(true);
                // duration = particle.main.duration;
            }
            await UniTask.Delay(TimeSpan.FromSeconds(duration));
            backgroundImage.enabled = true;
            skeletonGraphic.gameObject.SetActive(true);
            doneParticle.Play();
            var trackEntry = skeletonGraphic.AnimationState.SetAnimation(0, "animation", false);
            trackEntry.Event += (entry, e) =>
            {
                if (e.Data.Name == "well_done")
                {
                    EnableContent();
                }
            };

        }
        public void EnableContent()
        {
            content.SetActive(true);
        }
    }

    public class WinGameState : ViewState
    {
        public ReactiveCommand Play { get; } = new ReactiveCommand();
        public ReactiveCommand Claim { get; } = new ReactiveCommand();
        public ReactiveCommand ClaimAds { get; } = new ReactiveCommand();
    }
}