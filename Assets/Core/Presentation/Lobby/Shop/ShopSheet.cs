using System;
using Cysharp.Threading.Tasks;
using MXEngine.MXEngine.MVP;

namespace Core.Presentation.Lobby.Shop
{
    public sealed class ShopSheet : Sheet<ViewState>
    {
        public override UniTask InitializeState(ViewState state, Memory<object> args) => UniTask.CompletedTask;
    }
}
