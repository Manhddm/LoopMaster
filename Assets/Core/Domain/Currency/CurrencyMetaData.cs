using System;
using UnityEngine;

namespace Core.Domain.Currency
{
    [Serializable]
    public class CurrencyMetaData
    {
        public CurrencyType CurrencyType;
        public Sprite Icon;
        public string Name;
        public string Description;
    }
}