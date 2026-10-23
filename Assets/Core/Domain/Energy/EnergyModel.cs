using System;
using LoopMaster.Development.Scripts.Util;
using R3;

namespace Core.Domain.Energy
{
    public class EnergyModel
    {
        public ReactiveProperty<TimeSpan> RestoreCountDown { get; } = new();

        public ReactiveProperty<TimeSpan> InfiniteCountDown { get; } = new(TimeSpan.FromSeconds(600));

        //public ReactiveProperty<bool> ShowMax { get; } = new();
        public ReactiveProperty<int> Energy { get; } = new();

        public DateTime LastUpdateTime { get; set; }

        public bool IsFull => InfiniteCountDown.Value > TimeSpan.Zero || Energy.Value == GameConfig.MAX_ENERGY;
        public bool HasInfinite => InfiniteCountDown.Value > TimeSpan.Zero;
        public bool HasEnergy => Energy.Value > 0;
        public bool IsEmpty => !HasInfinite && !HasEnergy;


        public ReadOnlyReactiveProperty<EnergyStatus> Status { get; private set; }
        public ReadOnlyReactiveProperty<bool> IsInfiniteMode { get; private set; }

        public EnergyModel()
        {
            IsInfiniteMode = InfiniteCountDown.Select(timeSpan => timeSpan > TimeSpan.Zero)
                .ToReadOnlyReactiveProperty();
            Status = InfiniteCountDown.CombineLatest(RestoreCountDown, Energy, resultSelector: ResultSelector)
                .ToReadOnlyReactiveProperty();
        }

        private EnergyStatus ResultSelector(TimeSpan infinite, TimeSpan restore, int energy)
        {
            if (infinite > TimeSpan.Zero)
                return new EnergyStatus(false, infinite);
            var isMax = energy == GameConfig.MAX_ENERGY;
            return new EnergyStatus(isMax, restore);
        }
    }
}