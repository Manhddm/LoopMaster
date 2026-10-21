using System;

namespace Core.Domain.Energy
{
    public struct EnergyStatus
    {
        public bool IsMax;
        public TimeSpan Duration;

        public EnergyStatus(bool isMax, TimeSpan duration)
        {
            IsMax = isMax;
            Duration = duration;
        }
    }
}