using Core.Domain.Shared;
using Cysharp.Threading.Tasks;

namespace Core.Domain.Lobby.Home
{
    public interface IHomeAnimationRepository : IMasterRepository<IHomeAnimation>
    {
        UniTask InitializeAsync();
    }
}