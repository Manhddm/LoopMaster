using Core.APIGateway.Booster;
using Core.Domain.Booster;
using Core.Domain.Commands;
using Cysharp.Threading.Tasks;
using UnityEngine.Assertions;
using VitalRouter;

namespace Core.UseCase.Booster
{
    public class BoosterUseCase
    {
        private readonly BoosterAPIGateway _gateway;
        private readonly ICommandPublisher _publisher;
        // private readonly RemoteConfigUseCase _remoteConfigUseCase;

        public BoosterUseCase(BoosterAPIGateway boosterAPIGateway, ICommandPublisher publisher)
        {
            _gateway = boosterAPIGateway;
            _publisher = publisher;
            // _remoteConfigUseCase = remoteConfigUseCase;
        }

        public UniTask<BoosterModel> GetBooster(BoosterType boosterType)
        {
            return _gateway.GetModel(boosterType, 2);
        }

        public async UniTask Earn(BoosterModel model, int amount, string position)
        {
            Assert.IsFalse(amount < 0);
            model.Value.Value += amount;
            _ = _publisher.PublishAsync(new EarnItemCommand
            {
                Id = $"{model.BoosterType}",
                Volume = amount,
                Position = position
            });
            await _gateway.Update(model);
        }

        public async UniTask Spend(BoosterModel model, string position)
        {
            Assert.IsFalse(model.Value.Value < 1, "Booster left must be greater than 0");
            model.Value.Value--;
            _ = _publisher.PublishAsync(new SpendItemCommand
            {
                Id = $"{model.BoosterType}",
                Volume = 1,
                Position = position
            });
            await _gateway.Update(model);
        }
    }
}