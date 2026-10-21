using System;
using Core.UseCase.Energy;
using Core.Utility;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;
using R3;

namespace Core.Presentation.Energy
{
    public class EnergyPresenter : AppViewPresenter<EnergyView, EnergyViewState>
    {
        private readonly EnergyUseCase _energyUseCase;
        private readonly Action _addAction;

        private DisposableBag _bag;

        public EnergyPresenter(EnergyView view, EnergyUseCase energyUseCase, Action addAction = null) : base(view)
        {
            _energyUseCase = energyUseCase;
            _addAction = addAction;
        }

        protected override async UniTask Initialize(EnergyViewState state, EnergyView view)
        {
            var energyModel = await _energyUseCase.GetEnergyModel();
            state.Energy.Value = energyModel.Energy.Value;
            energyModel.Energy
                .SubscribeToReactiveProperty(state.Energy)
                .AddTo(ref _bag);
            energyModel.Status
                .SubscribeToReactiveProperty(state.UpdateStatus)
                .AddTo(ref _bag);
            energyModel.IsInfiniteMode
                .SubscribeToReactiveProperty(state.InfiniteMode)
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

        protected override void Dispose(EnergyViewState state, EnergyView view)
        {
            _bag.Dispose();
        }
    }
}