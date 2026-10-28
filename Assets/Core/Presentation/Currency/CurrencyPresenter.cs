using System;
using System.Threading;
using Core.Domain.Currency;
using Core.UseCase.Currency;
using Core.Utility;
using Cysharp.Threading.Tasks;
using R3;
using VContainer;
using VitalRouter;
using MXEngine.MXEngine.MVP;

namespace Core.Presentation.Currency
{
    [Routes]
    public partial class CurrencyPresenter : AppViewPresenter<CurrencyView, CurrencyViewState>
    {
        private CurrencyUseCase _currencyUseCase;
        private ICurrencyRepository _currencyRepository;
        private ICommandSubscribable _commandSubscribable;
        private readonly Action _addAction;
        private CurrencyType _currencyType;
        private DisposableBag _bag;
        
        public CurrencyPresenter(CurrencyView view, CurrencyType type, Action addAction = null) : base(view)
        {
            _currencyType = type;
            _addAction = addAction;
        }

        [Inject]
        public void Construct(CurrencyUseCase currencyUseCase, ICurrencyRepository currencyRepository,
            ICommandSubscribable commandSubscribable
        )
        {
            _currencyUseCase = currencyUseCase;
            _currencyRepository = currencyRepository;
            _commandSubscribable = commandSubscribable;
        }

        protected override async UniTask Initialize(CurrencyViewState state, CurrencyView view)
        {
            MapTo(_commandSubscribable);
            var currencyDatabase = await _currencyRepository.GetAsync();
            var currency = currencyDatabase != null ? currencyDatabase.GetByType(_currencyType) : null;
            if (currency != null)
            {
                state.Icon = currency.Icon;
            }
            var currencyModel = await _currencyUseCase.GetModel(_currencyType);
            currencyModel.Value
                     .SubscribeToReactiveProperty(state.Amount)
                     .AddTo(ref _bag);
            if (_addAction != null)
            {
                state.AddMoreCommand.ChangeCanExecute(true);
                state.AddMoreCommand.Subscribe(state, onNext: (_, viewState) => _addAction?.Invoke())
                     .AddTo(ref _bag);
            }
            else
            {
                state.AddMoreCommand.ChangeCanExecute(false);
            }
        }

        [Route]
        private async UniTask On(CurrencyUpdateCommand command)
        {
            if (command.CurrencyType != _currencyType)
                return;

            if (command.IsAnimation)
            {
                CancellationTokenSource cts = new CancellationTokenSource();
                CancellationToken token = cts.Token;
                cts.CancelAfter(2000);
                token.ThrowIfCancellationRequested();
                try
                {
                    await View.SpawnOnPosition(command.Position, token);
                }
                catch (Exception e)
                {
                    await UniTask.SwitchToMainThread();
                    View.UpdateCurrentAmount();
                }
            }
            else
            {
                View.UpdateCurrentAmount();
            }
        }

        protected override void Dispose(CurrencyViewState state, CurrencyView view)
        {
            _bag.Dispose();
            UnmapRoutes();
            //UnityEngine.Debug.Log("CurrencyPresenter UnmapRoutes");
        }
    }
}