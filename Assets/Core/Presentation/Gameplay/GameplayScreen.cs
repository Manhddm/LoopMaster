using System;
using Cysharp.Threading.Tasks;
using LitMotion.Animation;
using MXEngine.MXEngine.MVP;
using R3;
// using R3.UnityUIComponentExtensions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Core.Presentation.Gameplay
{
    public class GameplayScreen : Screen<GameplayScreenState>
    {
        [SerializeField] private Button pauseButton;
        [SerializeField] private TMP_Text textCurrentLevel;
        [SerializeField] private TMP_Text textCapacity;
        [SerializeField] private Image progressBar;
        [SerializeField] private LitMotionAnimation moveOutAnimation;
        
        private DisposableBag _bag;
        private int _maxCapacity;
        public override UniTask InitializeState(GameplayScreenState state, Memory<object> args)
        {
            textCurrentLevel.text = $"{state.CurrentLevel}";
            _maxCapacity = state.MaxCapacity;
            pauseButton.OnClickAsObservable().Subscribe(_ => state.PauseCommand.Execute(_)).AddTo(ref _bag);
            state.CurrentCapacity.Subscribe(UpdateCapacity).AddTo(ref _bag);
            return UniTask.CompletedTask;
        }

        private void UpdateCapacity(int capacity)
        {
            textCapacity.text = $"{capacity/10}/{_maxCapacity/10}";
            progressBar.fillAmount = capacity / (float) _maxCapacity;
        }
        protected override void OnDestroy()
        {
            _bag.Dispose();
            // _isDisposed = true;
        }

        public async UniTask MoveOut()
        {
            moveOutAnimation.Play();
            await UniTask.WaitUntil(() => moveOutAnimation.IsPlaying == false);
        }
    }
}