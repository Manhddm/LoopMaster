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
        [Header("Optional - tách riêng trạng thái Full / Infinite")]
        [SerializeField] private TMP_Text fullText;
        [SerializeField] private GameObject infiniteIcon;

        private DisposableBag _bag;
        private bool _isInfinite;
        private EnergyStatus _status;
        protected override UniTask Initialize(EnergyViewState state)
        {
            _bag.Dispose();
            _bag = new DisposableBag();
            _isInfinite = false;
            _status = default;
            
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
            _status = value;
            if (!value.IsMax)
                countDownText.text = value.Duration.TimeFormatSimple();
            else if (fullText == null)
                countDownText.text = "Max";
            RefreshLabels();
        }
        
        private void OnUpdateInfiniteMode(bool isInfinite)
        {
            _isInfinite = isInfinite;
            // Fallback: nếu không có infiniteIcon riêng thì đổi sprite như cũ
            if (infiniteIcon == null)
                energyIcon.sprite = isInfinite ? infiniteSprite : normalSprite;
            else
                energyIcon.gameObject.SetActive(!isInfinite);
            amountText.gameObject.SetActive(!isInfinite);
            RefreshLabels();
        }

        // Chỉ hiển thị một nhãn tại một thời điểm để TimeText/FullText/Icon không chồng nhau
        private void RefreshLabels()
        {
            if (infiniteIcon != null)
                infiniteIcon.SetActive(_isInfinite);
            if (fullText != null)
            {
                fullText.gameObject.SetActive(!_isInfinite && _status.IsMax);
                countDownText.gameObject.SetActive(!_isInfinite && !_status.IsMax);
            }
            else if (infiniteIcon != null)
            {
                countDownText.gameObject.SetActive(!_isInfinite);
            }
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