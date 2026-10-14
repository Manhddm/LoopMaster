using Cysharp.Threading.Tasks;

namespace Core.Domain.Shared
{
    public interface IMasterGateway<in TKey, TModel>
    {
        UniTask<TModel> GetModel(TKey key);
        UniTask Update(TModel model);
    }
}