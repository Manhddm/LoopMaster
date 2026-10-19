using R3;

namespace Core.Domain.Currency
{
    public class CurrencyModel
    {
        public CurrencyType CurrencyType { get; }
        public ReactiveProperty<int> Value { get; }

        public CurrencyModel(CurrencyType currencyType, int value)
        {
            CurrencyType = currencyType;
            Value = new ReactiveProperty<int>(value);
        }
    }
}