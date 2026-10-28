using Core.Domain.Currency;
using UnityEngine;
using VitalRouter;

namespace Core.UseCase.Currency
{
    public struct CurrencyUpdateCommand : ICommand
    {
        public CurrencyType CurrencyType;
        public bool IsAnimation;
        public Vector3 Position;
    }
}