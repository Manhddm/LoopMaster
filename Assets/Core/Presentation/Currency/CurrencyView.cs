using System.Threading;
using Core.Utility;
using Cysharp.Threading.Tasks;
using LitMotion;
using MXEngine.MXEngine.MVP;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Core.Presentation.Currency
{
    public class CurrencyView : AppView<CurrencyViewState>
    {
        [SerializeField] private TMP_Text amountText;
        [SerializeField] private Button addMoreButton;
        [SerializeField] private Image icon;
        [SerializeField] private ParticleSystem receiveParticle;

        [SerializeField] private RectTransform sfxPanel;

        // [SerializeField] private DOTweenAnimation updateAnimation;
        [SerializeField] private Canvas panelCanvas;
        private DisposableBag _bag;
        private bool _isInAnimation;
        private readonly ReactiveCommand _updateCommand = new();
        private readonly ReactiveProperty<int> _currentAmount = new();
        private readonly ReactiveProperty<int> _previousAmount = new();
        private CancellationToken _cancellationToken;

        protected override UniTask Initialize(CurrencyViewState state)
        {
            panelCanvas.overrideSorting = false;
            icon.sprite = state.Icon;
            state.Amount
                .SubscribeToReactiveProperty(_currentAmount)
                .AddTo(ref _bag);
            state.Amount
                .SkipLast(1)
                .SubscribeToReactiveProperty(_previousAmount)
                .AddTo(ref _bag);
            amountText.text = GetAmountText(state.Amount.Value);
            addMoreButton.OnClickAsObservable()
                .Where(_ => !_isInAnimation)
                .SubscribeToCommand(state.AddMoreCommand)
                .AddTo(ref _bag);
            addMoreButton.gameObject.SetActive(state.AddMoreCommand.CanExecute());
            // updateAnimation.tween.Complete();
            _cancellationToken = gameObject.GetCancellationTokenOnDestroy();
            return UniTask.CompletedTask;
        }

        public async UniTaskVoid UpdateCurrentAmount()
        {
            // await DOVirtual.Float(_previousAmount.Value, _currentAmount.Value, 0.65f, OnAmountUpdate);
            await LMotion.Create((float)_previousAmount.Value,(float) _currentAmount.Value, 0.65f).Bind(OnAmountUpdate);
            await UniTask.Delay(450, ignoreTimeScale: true, cancellationToken: _cancellationToken);
            if (_cancellationToken.IsCancellationRequested)
                return;
            panelCanvas.overrideSorting = false;
            _isInAnimation = false;
        }

        public async UniTask SpawnOnPosition(Vector3 position, CancellationToken token)
        {
            var point = transform.InverseTransformPoint(position);
            point.z = sfxPanel.localPosition.z;
            sfxPanel.localPosition = point;
            receiveParticle.Play();
            panelCanvas.overrideSorting = true;
            _isInAnimation = true;
            await _updateCommand.ToNextValueUniTask(token);
            // updateAnimation.tween.Rewind();
            //updateAnimation.tween.PlayForward();
            //AudioManager.PlaySound(SoundType.CollectCoins);
            UpdateCurrentAmount().Forget();
        }
        public void PlayUpdateAnimation()
        {
            // AudioManager.PlaySound(SoundType.CollectCoins);
            _updateCommand.Execute(Unit.Default);
        }

        private void OnAmountUpdate(float value)
        {
            amountText.text = GetAmountText(Mathf.RoundToInt(value));
        }

        private string GetAmountText(int amount)
        {
            return amount.ShortenSuffix();
        }
    }


    public class CurrencyViewState : ViewState
    {
        public ReactiveCommand AddMoreCommand { get; } = new();
        public ReactiveProperty<int> Amount { get; } = new();

        public Sprite Icon { get; set; }
    }
}