using Core.Domain.Shared;
using Cysharp.Threading.Tasks;

namespace Core.UseCase.Shared
{
    public class BaseUseCase<TKey, TModel>
    {
        private readonly IMasterGateway<TKey, TModel> _gateway;

        public BaseUseCase(IMasterGateway<TKey, TModel> gateway)
        {
            _gateway = gateway;
        }

        public UniTask<TModel> GetModel(TKey key)
        {
            return _gateway.GetModel(key);
        }

        public UniTask Update(TModel model)
        {
            return _gateway.Update(model);
        }
    }
}