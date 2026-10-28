using System.Threading;
using Core.Utility;
using Cysharp.Threading.Tasks;
using LitMotion;
using LitMotion.Animation;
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
        [SerializeField] private LitMotionAnimation receiveAnimation;
        [SerializeField] private RectTransform sfxPanel;

        // [SerializeField] private DOTweenAnimation updateAnimation;
        [SerializeField] private Canvas panelCanvas;
        private DisposableBag _bag;
        private bool _isInAnimation;
        private readonly ReactiveCommand _updateCommand = new();
        private readonly ReactiveProperty<int> _currentAmount = new();
        private readonly ReactiveProperty<int> _previousAmount = new();
        private CancellationToken _cancellationToken;

        public Transform IconTransform => icon != null ? icon.transform : transform;

        protected override UniTask Initialize(CurrencyViewState state)
        {
            if (panelCanvas != null)
            {
                panelCanvas.overrideSorting = false;
            }

            if (icon != null && state.Icon != null)
            {
                icon.sprite = state.Icon;
            }

            _cancellationToken = gameObject.GetCancellationTokenOnDestroy();
            _previousAmount.Value = state.Amount.Value;
            _currentAmount.Value = state.Amount.Value;
            if (amountText != null)
            {
                amountText.text = GetAmountText(state.Amount.Value);
            }

            state.Amount
                .Subscribe(this, static (newAmount, self) =>
                {
                    if (newAmount == self._currentAmount.Value)
                        return;

                    self._previousAmount.Value = self._currentAmount.Value;
                    self._currentAmount.Value = newAmount;
                    if (!self._isInAnimation)
                    {
                        self.UpdateCurrentAmount().Forget();
                    }
                })
                .AddTo(ref _bag);

            if (addMoreButton != null)
            {
                bool canExecute = state.AddMoreCommand.CanExecute();
                addMoreButton.OnClickAsObservable()
                    .Where(_ => !_isInAnimation)
                    .SubscribeToCommand(state.AddMoreCommand)
                    .AddTo(ref _bag);

                if (addMoreButton.gameObject != gameObject)
                {
                    addMoreButton.gameObject.SetActive(canExecute);
                }
                else
                {
                    addMoreButton.interactable = canExecute;
                    addMoreButton.enabled = canExecute;
                }
            }

            return UniTask.CompletedTask;
        }

        public void SetHoldAutoUpdate(bool hold)
        {
            _isInAnimation = hold;
        }

        public void PlayReceiveImpact()
        {
            if (receiveParticle != null)
            {
                receiveParticle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                receiveParticle.Play(true);
            }

            // if (icon != null)
            // {
            //     Transform iconTr = icon.transform;
            //     LMotion.Create(Vector3.one * 1.28f, Vector3.one, 0.18f)
            //         .WithEase(Ease.OutBack)
            //         .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
            //         .Bind(iconTr, static (scale, tr) =>
            //         {
            //             if (tr != null) tr.localScale = scale;
            //         });
            // }
            if (receiveAnimation.IsPlaying) return;
            receiveAnimation.Restart();
        }

        public async UniTask UpdateCurrentAmountAsync(float duration = 0.55f)
        {
            int from = _previousAmount.Value;
            int to = _currentAmount.Value;
            _previousAmount.Value = to;

            if (amountText == null)
            {
                _isInAnimation = false;
                return;
            }

            await LMotion.Create((float)from, (float)to, duration)
                .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                .Bind(OnAmountUpdate)
                .ToUniTask(_cancellationToken);

            if (_cancellationToken.IsCancellationRequested)
                return;

            amountText.text = GetAmountText(to);
            if (panelCanvas != null)
            {
                panelCanvas.overrideSorting = false;
            }
            _isInAnimation = false;
        }

        public async UniTaskVoid UpdateCurrentAmount()
        {
            await UpdateCurrentAmountAsync(0.55f);
        }

        public async UniTask SpawnOnPosition(Vector3 position, CancellationToken token)
        {
            if (sfxPanel != null)
            {
                var point = transform.InverseTransformPoint(position);
                point.z = sfxPanel.localPosition.z;
                sfxPanel.localPosition = point;
            }
            if (receiveParticle != null)
            {
                receiveParticle.Play(true);
            }
            if (panelCanvas != null)
            {
                panelCanvas.overrideSorting = true;
            }
            _isInAnimation = true;
            await _updateCommand.ToNextValueUniTask(token);
            UpdateCurrentAmount().Forget();
        }

        public void PlayUpdateAnimation()
        {
            _updateCommand.Execute(Unit.Default);
        }

        private void OnAmountUpdate(float value)
        {
            if (amountText != null)
            {
                amountText.text = GetAmountText(Mathf.RoundToInt(value));
            }
        }

        private string GetAmountText(int amount)
        {
            return amount.ShortenSuffix();
        }

        private void OnDestroy()
        {
            _bag.Dispose();
        }
    }


    public class CurrencyViewState : ViewState
    {
        public ReactiveCommand AddMoreCommand { get; } = new();
        public ReactiveProperty<int> Amount { get; } = new();

        public Sprite Icon { get; set; }
    }
}