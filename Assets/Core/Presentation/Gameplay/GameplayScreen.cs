using System;
using Cysharp.Threading.Tasks;
using LitMotion;
using LitMotion.Animation;
using LitMotion.Extensions;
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
        [SerializeField] private GameObject shuffleMask;
        [SerializeField] private Button shuffleCloseButton;

        private DisposableBag _bag;
        private int _maxCapacity;
        private int _currentCapacity;
        public bool CanPlayExtraSlot => extraSlotEffect != null && extraSlotEffect.isActiveAndEnabled && !extraSlotEffect.IsPlaying;
        public Subject<Unit> ShuffleCloseRequested { get; } = new();

        public override async UniTask InitializeState(GameplayScreenState state, Memory<object> args)
        {
            textCurrentLevel.text = $"{state.CurrentLevel}";
            _maxCapacity = state.MaxCapacity.Value;
            pauseButton.OnClickAsObservable().Subscribe(_ => state.PauseCommand.Execute(_)).AddTo(ref _bag);
            shuffleCloseButton.OnClickAsObservable()
                .Subscribe(_ => ShuffleCloseRequested.OnNext(Unit.Default)).AddTo(ref _bag);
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

        /// <summary>
        /// Bật/tắt ShuffleMask (màn tối + nút X) theo SwapSelectionCommand, và khóa
        /// tương tác các nút HUD trong lúc đang chọn khay Swap/Shuffle.
        /// </summary>
        public void SetShuffleMaskActive(bool active)
        {
            shuffleMask.SetActive(active);
            pauseButton.interactable = !active;
            // Booster có thể chưa được cấu hình trên prefab; giữ đúng optional như InitializeState.
            if (undoButton != null) undoButton.SetLocked(active);
            if (extraSlotButton != null) extraSlotButton.SetLocked(active);
            if (swapButton != null) swapButton.SetLocked(active);
        }

        private void UpdateCapacity(int capacity)
        {
            _currentCapacity = capacity;
            textCapacity.SetText("{0}/{1}", capacity, _maxCapacity);
            var currentAmount = progressBar.fillAmount;
            var nextAmount = capacity / (float)_maxCapacity;
            LMotion.Create(currentAmount, nextAmount, 0.15f).BindToFillAmount(progressBar);
            // progressBar.fillAmount =  capacity / (float)_maxCapacity;
        }
        protected override void OnDestroy()
        {
            CancelExtraSlot();
            _bag.Dispose();
            ShuffleCloseRequested.Dispose();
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
