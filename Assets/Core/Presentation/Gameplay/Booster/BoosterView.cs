using Core.Domain.Booster;
using Core.Utility;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Core.Presentation.Gameplay.Booster
{
    public class BoosterView : AppView<BoosterViewState>
    {
        [SerializeField] private Button unlockedButton;
        [SerializeField] private Button lockedButton;
        [SerializeField] private TMP_Text amountText;
        [SerializeField] private Image boosterIcon;
        [SerializeField] private Image amountBadge;
        [SerializeField] private Sprite emptyBadgeSprite;
        [SerializeField] private Sprite busySprite;
        [SerializeField] private Sprite norSprite;
        [SerializeField] private RectTransform lockedPanel;
        [SerializeField] private TMP_Text levelUnlockText;
        [SerializeField] private RectTransform unlockedPanel;
        private DisposableBag _bag;
        private BoosterViewState _state;
        protected override UniTask Initialize(BoosterViewState state)
        {
            _state = state;
            boosterIcon.sprite = state.Data.Icon;
            unlockedButton.SubscribeToThrottleCommand(state.UseCommand)
                .AddTo(ref _bag);
            state.Amount.Subscribe(RefreshAmount)
                .AddTo(ref _bag);
            state.CanUse.Subscribe(UpdateBoosterIcon).AddTo(ref _bag);
            state.IsBusy.Subscribe(_ => RefreshInteractable()).AddTo(ref _bag);
            state.IsBusy.Subscribe(_ => Debug.Log($"Booster {state.BoosterType} is busy: {_}")).AddTo(ref _bag);
            state.IsUnlocked
                .Subscribe(OnBoosterUnlocked)
                .AddTo(ref _bag);
            state.LevelUnlock.Subscribe(level => levelUnlockText.SetText("Lvl.{0}", level));
            return UniTask.CompletedTask;
        }

        private void UpdateBoosterIcon(bool canUse)
        {
            if (busySprite == null || norSprite == null) return;
            if (canUse)
            {
                boosterIcon.sprite = norSprite;
            }
            else
            {
                boosterIcon.sprite = busySprite;
            }
        }
        private void RefreshAmount(int amount)
        {
            if (amount > 0) amountText.SetText("{0}", amount);
            else amountText.SetText("+");
            RefreshInteractable();
        }
        private void RefreshInteractable() => unlockedButton.interactable =
            !_locked && _state.IsUnlocked.Value && !_state.IsBusy.Value && _state.Amount.Value > 0;

        /// <summary>
        /// Khóa booster trong lúc ShuffleMask bật (đang chọn khay Swap/Shuffle), tự khôi phục khi lên trời.
        /// </summary>
        public void SetLocked(bool locked)
        {
            _locked = locked;
            RefreshInteractable();
        }
        private bool _locked;
        private void OnBoosterUnlocked(bool isUnlocked)
        {
            if (unlockedPanel != null) unlockedPanel.gameObject.SetActive(isUnlocked);
            if (lockedPanel != null) lockedPanel.gameObject.SetActive(!isUnlocked);
            RefreshInteractable();
            //bgImage.color = isUnlocked ? Color.white : lockedColor;
            //boosterIcon.color = isUnlocked ? Color.white : lockedColor;
        }
        private void OnDestroy() => _bag.Dispose();
    }

    public class BoosterViewState : ViewState
    {
        public ReactiveCommand UseCommand { get; } = new();
        public ReactiveProperty<bool> CanUse { get; } = new();
        public ReactiveProperty<int> Amount { get; } = new();
        public ReactiveProperty<bool> IsUnlocked { get; } = new();
        public ReactiveProperty<bool> IsBusy { get; } = new();
        public ReactiveProperty<int> LevelUnlock { get; } = new();
        public BoosterType BoosterType { get; set; }
        public BoosterMetadata Data { get; set; }
        protected override void InternalDispose()
        {
            UseCommand.Dispose();
            Amount.Dispose();
            IsUnlocked.Dispose();
            IsBusy.Dispose();
            CanUse.Dispose();
        }
    }
}
