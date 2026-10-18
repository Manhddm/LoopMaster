using System.Threading;
using Core.APIGateway.Currency;
using Core.Domain.Commands;
using Core.Domain.Currency;
using Core.UseCase.Shared;
using Core.Utility;
using Cysharp.Threading.Tasks;
using LoopMaster.Development.Scripts.Util;
using UnityEngine;
using UnityEngine.Assertions;
using VitalRouter;

namespace Core.UseCase.Currency
{
    public class CurrencyUseCase : BaseUseCase<CurrencyType, CurrencyModel>
    {
        private readonly ICommandPublisher _publisher;
        public CurrencyUseCase(CurrencyAPIGateway gateway, ICommandPublisher publisher) : base(gateway)
        {
            _publisher = publisher;
        }

        public async UniTask AddCurrency(CurrencyModel currencyModel, int amount,
            string position = GameConfig.DEFAULT_POSITION)
        {
            Assert.IsFalse(amount < 0);
            currencyModel.Value.Value += amount;
            _ = _publisher.PublishAsync(new EarnCurrencyCommand
            {
                Currency = currencyModel.CurrencyType.ToString(),
                Volume = amount,
                Position = position
            });
            await Update(currencyModel);
        }

        public async UniTask SpendCurrency(CurrencyModel currencyModel, int amount,
            string position)
        {
            Assert.IsFalse(amount < 0);
            Assert.IsFalse(currencyModel.Value.Value < amount, "Currency left must be greater than 0");
            currencyModel.Value.Value -= amount;
            _ = _publisher.PublishAsync(new SpendCurrencyCommand
            {
                Currency = currencyModel.CurrencyType.ToString(),
                Volume = amount,
                Position = position
            });
            await Update(currencyModel);
        }

        public UniTask PublishUpdateCommand(CurrencyType currencyType, CancellationToken token = default)
        {
            return _publisher.PublishAsync(new CurrencyUpdateCommand { CurrencyType = currencyType, IsAnimation = false }, token).AsUniTask();
        }

        public UniTask PublishUpdateAnimationCommand(CurrencyType currencyType, Vector3 position, CancellationToken token = default)
        {
            return _publisher.PublishAsync(new CurrencyUpdateCommand { CurrencyType = currencyType, IsAnimation = true, Position = position }, token)
                .AsUniTask();
        }
    }
}