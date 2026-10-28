using Cysharp.Threading.Tasks;

namespace Core.Domain.Shared
{
    public interface IMasterRepository<T>
    {
        T Get();
        UniTask<T> GetAsync();
    }
}