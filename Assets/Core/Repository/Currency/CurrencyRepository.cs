using Core.Domain.Currency;
using Core.Repository.Shared;

namespace Core.Repository.Currency
{
    public class CurrencyRepository : BaseRepository<CurrencyType, CurrencyMetaData, ICurrencyDatabase>,
        ICurrencyRepository
    {
        public override string AddressPath => "CurrencyDatabase";
    }
}