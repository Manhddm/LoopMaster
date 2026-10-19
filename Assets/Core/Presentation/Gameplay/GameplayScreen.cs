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
        [SerializeField] private Booster.BoosterView undoButton;
        [SerializeField] private Booster.BoosterView extraSlotButton;
        [SerializeField] private Booster.BoosterView swapButton;
        [SerializeField] private Booster.ExtraSlotEffect extraSlotEffect;
        
        private DisposableBag _bag;
        private int _maxCapacity;
        private int _currentCapacity;
        public bool CanPlayExtraSlot => extraSlotEffect != null && extraSlotEffect.isActiveAndEnabled && !extraSlotEffect.IsPlaying;
        public override async UniTask InitializeState(GameplayScreenState state, Memory<object> args)
        {
            textCurrentLevel.text = $"{state.CurrentLevel}";
            _maxCapacity = state.MaxCapacity.Value;
            pauseButton.OnClickAsObservable().Subscribe(_ => state.PauseCommand.Execute(_)).AddTo(ref _bag);
            state.CurrentCapacity.Subscribe(UpdateCapacity).AddTo(ref _bag);
            state.MaxCapacity.Subscribe(maximum =>
            {
                _maxCapacity = maximum;
                UpdateCapacity(_currentCapacity);
            }).AddTo(ref _bag);
            if (undoButton != null) await undoButton.InitializeAsync(state.Undo);
            if (extraSlotButton != null) await extraSlotButton.InitializeAsync(state.ExtraSlot);
            if (swapButton != null) await swapButton.InitializeAsync(state.Swap);
        }

        private void UpdateCapacity(int capacity)
        {
            _currentCapacity = capacity;
            textCapacity.SetText("{0}/{1}", capacity / 10, _maxCapacity / 10);
            progressBar.fillAmount = _maxCapacity > 0 ? capacity / (float)_maxCapacity : 0f;
        }
        protected override void OnDestroy()
        {
            CancelExtraSlot();
            _bag.Dispose();
            // _isDisposed = true;
        }
        protected override void OnDisable()
        {
            CancelExtraSlot();
            base.OnDisable();
        }

        public bool PlayExtraSlot(Action badge, Action impact, Action complete, Action cancel) =>
            CanPlayExtraSlot && extraSlotEffect.Play(extraSlotButton.transform, progressBar.transform, badge, impact, complete, cancel);

        public void CancelExtraSlot()
        {
            if (extraSlotEffect != null) extraSlotEffect.Cancel();
        }

        public async UniTask MoveOut()
        {
            moveOutAnimation.Play();
            await UniTask.WaitUntil(() => moveOutAnimation.IsPlaying == false);
        }
    }
}
