using Core.Domain.Energy;
using Core.Utility;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Core.Presentation.Energy
{
    public class EnergyView : AppView<EnergyViewState>
    {
        [SerializeField] private TMP_Text amountText;
        [SerializeField] private TMP_Text countDownText;
        [SerializeField] private Image energyIcon;
        [SerializeField] private Sprite normalSprite;
        [SerializeField] private Sprite infiniteSprite;
        [SerializeField] private Button addButton;

        private DisposableBag _bag;
        protected override UniTask Initialize(EnergyViewState state)
        {
            _bag.Dispose();
            _bag = new DisposableBag();
            
            state.Energy
                .Subscribe(OnUpdateEnergyValue)
                .AddTo(ref _bag);
            state.UpdateStatus
                .Subscribe(OnUpdateCountDown)
                .AddTo(ref _bag);
            state.InfiniteMode
                .Subscribe(OnUpdateInfiniteMode)
                .AddTo(ref _bag);
            addButton.SubscribeToThrottleCommand(state.AddMoreCommand)
                .AddTo(ref _bag);
            addButton.gameObject.SetActive(state.AddMoreCommand.CanExecute());
            return UniTask.CompletedTask;
        }

        private void OnDestroy()
        {
            _bag.Dispose();
        }

        private void OnUpdateEnergyValue(int energy)
        {
            amountText.text = $"{energy}";
        }
        
        private void OnUpdateCountDown(EnergyStatus value)
        {
            var status = value.IsMax ? "Max" : value.Duration.TimeFormatSimple();
            countDownText.text = status;
        }
        
        private void OnUpdateInfiniteMode(bool isInfinite)
        {
            energyIcon.sprite = isInfinite ? infiniteSprite : normalSprite;
            amountText.gameObject.SetActive(!isInfinite);
        }
    }

    public class EnergyViewState : ViewState
    {
        public ReactiveProperty<EnergyStatus> UpdateStatus { get; } = new();
        public ReactiveProperty<bool> InfiniteMode { get; } = new();
        public ReactiveProperty<int> Energy { get; } = new();
        public ReactiveCommand AddMoreCommand { get; } = new();
    }
}