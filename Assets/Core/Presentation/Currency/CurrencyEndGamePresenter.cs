using System;
using System.Threading;
using Core.Domain.Currency;
using Core.Presentation.Energy;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;
using R3;
using UnityEngine;
using VContainer;

namespace Core.Presentation.Currency
{
    public class CurrencyEndGamePresenter : ActivityPresenter<CurrencyEndgameActivity, CurrencyEndGameViewState>
    {
        private readonly bool _canShowEnergy;
        private DisposableBag _bag;
        private CurrencyPresenter _goldPresenter;
        private EnergyPresenter _energyPresenter;

        public CurrencyEndGamePresenter(CurrencyEndgameActivity view, bool canShowEnergy) : base(view)
        {
            _canShowEnergy = canShowEnergy;
        }

        [Inject]
        public void Construct(CurrencyPresenterFactory currencyPresenterFactory,
            EnergyPresenterFactory energyPresenterFactory)
        {
            _goldPresenter = currencyPresenterFactory.Create(View.GoldView, CurrencyType.Gold);
            _energyPresenter = energyPresenterFactory.Create(View.EnergyView);
        }

        protected override UniTask Initialize(Memory<object> args, CurrencyEndGameViewState state,
            CurrencyEndgameActivity view)
        {
            state.CanShowEnergy = _canShowEnergy;
            _goldPresenter.Initialize();
            _energyPresenter.Initialize();

            _goldPresenter.AddTo(ref _bag);
            _energyPresenter.AddTo(ref _bag);

            _bag.AddTo(view);
            return UniTask.CompletedTask;
        }

        public void HoldGoldAutoUpdate(bool hold)
        {
            View.HoldGoldAutoUpdate(hold);
        }

        public UniTask PlayFlyCoinsAsync(Vector3 startWorldPos, int count = -1, CancellationToken token = default)
        {
            return View.PlayFlyCoinsAsync(startWorldPos, count, token);
        }

        protected override void Dispose(CurrencyEndGameViewState state, CurrencyEndgameActivity view)
        {
            _bag.Dispose();
        }
    }
}
