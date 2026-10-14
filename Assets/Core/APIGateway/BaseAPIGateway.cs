using System.Collections.Generic;
using Core.Domain.Shared;
using Cysharp.Threading.Tasks;

namespace Core.APIGateway
{
    public abstract class BaseAPIGateway<TKey, TModel> : IMasterGateway<TKey, TModel>
    {
        private readonly Dictionary<TKey, TModel> _currencies = new();
        public UniTask<TModel> GetModel(TKey key)
        {
            if (!_currencies.TryGetValue(key, out TModel model))
            {
                model = LoadFromPlayerPref(key);
                _currencies.Add(key, model);
            }
            return UniTask.FromResult(model);
        }

        public UniTask Update(TModel model)
        {
            SaveToPlayerPref(model);
            return UniTask.CompletedTask;
        }

        protected abstract TModel LoadFromPlayerPref(TKey key);

        protected abstract void SaveToPlayerPref(TModel model);

    }
}