using Core.Domain.Currency;
using UnityEngine;

namespace Core.APIGateway.Currency
{
    public class CurrencyAPIGateway : BaseAPIGateway<CurrencyType, CurrencyModel>
    {
        protected override CurrencyModel LoadFromPlayerPref(CurrencyType key)
        {
            return new CurrencyModel(key, PlayerPrefs.GetInt($"Currency_{key}", 0));
        }

        protected override void SaveToPlayerPref(CurrencyModel model)
        {
            PlayerPrefs.SetInt($"Currency_{model.CurrencyType}", model.Value.Value);
        }
    }
}