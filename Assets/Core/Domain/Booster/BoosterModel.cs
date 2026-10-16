using R3;

namespace Core.Domain.Booster
{
    public class BoosterModel
    {
        public BoosterType BoosterType { get; }
        public ReactiveProperty<int> Value { get; }

        public BoosterModel(BoosterType boosterType, int value)
        {
            BoosterType = boosterType;
            Value = new ReactiveProperty<int>(value);
        }
    }
}