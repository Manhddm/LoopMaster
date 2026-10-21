using System;
using Cysharp.Threading.Tasks;

namespace Core.Domain.Lobby.Home
{
    public interface IHomeAnimation : IDisposable
    {
        UniTask InitializeAsync();
        UniTask PlayEnter();
        UniTask PlayLeave();
        void SetActive(bool isActive);
    }
}