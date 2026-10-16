using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;
using UnityEngine;

namespace Core.Presentation.WinGame
{
    public sealed class FirstStepWonActivity : Activity<FirstStepWonState>
    {
        [SerializeField] private ParticleSystem[] preWinParticles;
        [SerializeField, Min(0f)] private float doneDelay = 1.5f;

        private CancellationTokenSource _playCancellation;

        public override UniTask InitializeState(FirstStepWonState state, Memory<object> args)
        {
            StopCelebration();
            return UniTask.CompletedTask;
        }

        public async UniTask PlayCelebrationAsync()
        {
            StopCelebration();
            _playCancellation = CancellationTokenSource.CreateLinkedTokenSource(
                this.GetCancellationTokenOnDestroy());
            var token = _playCancellation.Token;

            foreach (var particle in preWinParticles)
                PlayParticle(particle);
            
            await UniTask.Delay(TimeSpan.FromSeconds(doneDelay),
                ignoreTimeScale: true, cancellationToken: token);
        }

        public void StopCelebration()
        {
            if (_playCancellation != null)
            {
                _playCancellation.Cancel();
                _playCancellation.Dispose();
                _playCancellation = null;
            }

            foreach (var particle in preWinParticles)
                StopParticle(particle);
        }

        private static void PlayParticle(ParticleSystem particle)
        {
            if (particle == null)
                return;

            particle.gameObject.SetActive(true);
            var main = particle.main;
            main.useUnscaledTime = true;
            particle.Play(true);
        }

        private static void StopParticle(ParticleSystem particle)
        {
            if (particle == null)
                return;

            particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            particle.gameObject.SetActive(false);
        }
    }

    public sealed class FirstStepWonState : ViewState
    {
    }
}
