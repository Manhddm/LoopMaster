using System;
using Core.UseCase.Energy;

namespace Core.Presentation.Energy
{
    public class EnergyPresenterFactory
    {
        private readonly EnergyUseCase _energyUseCase;

        public EnergyPresenterFactory(EnergyUseCase energyUseCase)
        {
            _energyUseCase = energyUseCase;
        }

        public EnergyPresenter Create(EnergyView view, Action addAction = null)
        {
            return new EnergyPresenter(view, _energyUseCase, addAction);
        }
    }
}