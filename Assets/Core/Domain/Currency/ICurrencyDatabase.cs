using Core.Domain.Shared;

namespace Core.Domain.Currency
{
    public interface ICurrencyDatabase : IMasterDatabase<CurrencyType, CurrencyMetaData>
    {
        
    }
}