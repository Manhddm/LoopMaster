using System.Collections.Generic;
using Core.Domain.Currency;
using Core.Domain.Shared;
using UnityEngine;

namespace Core.Repository.Currency
{
    [CreateAssetMenu(fileName = "CurrencyDatabase", menuName = "Database/CurrencyDatabase")]
    public class CurrencyDatabase : BaseDatabase<CurrencyType, CurrencyMetaData>, ICurrencyDatabase
    {
        public IEnumerable<CurrencyMetaData> GetCurrencies()
        {
            foreach (var metadata in Datas.Values)
            {
                yield return metadata;
            }
        }
    }
}
