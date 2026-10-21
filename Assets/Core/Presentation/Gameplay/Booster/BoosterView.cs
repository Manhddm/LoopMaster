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
        [SerializeField] private RectTransform lockedPanel;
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
            state.IsBusy.Subscribe(_ => RefreshInteractable()).AddTo(ref _bag);
            state.IsUnlocked
                .Subscribe(OnBoosterUnlocked)
                .AddTo(ref _bag);
            return UniTask.CompletedTask;
        }
        private void RefreshAmount(int amount)
        {
            if (amount > 0) amountText.SetText("{0}", amount);
            else amountText.SetText("+");
            RefreshInteractable();
        }
        private void RefreshInteractable() => unlockedButton.interactable =
            _state.IsUnlocked.Value && !_state.IsBusy.Value && _state.Amount.Value > 0;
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
        public ReactiveCommand QuoteCommand { get; } = new();
        public ReactiveProperty<int> Amount { get; } = new();
        public ReactiveProperty<bool> IsUnlocked { get; } = new();
        public ReactiveProperty<bool> IsBusy { get; } = new();
        public BoosterType BoosterType { get; set; }
        public BoosterMetadata Data { get; set; }
        protected override void InternalDispose()
        {
            UseCommand.Dispose();
            QuoteCommand.Dispose();
            Amount.Dispose();
            IsUnlocked.Dispose();
            IsBusy.Dispose();
        }
    }
}
