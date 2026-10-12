using Cysharp.Threading.Tasks;
using UnityEngine;

namespace MXEngine.MXEngine.MVP
{
    public abstract class AppView<TState> : MonoBehaviour
        where TState : ViewState
    {
        private bool _isInitialized;

        public async UniTask InitializeAsync(TState state)
        {
            if (_isInitialized)
                return;

            _isInitialized = true;

            await Initialize(state);
        }

        protected abstract UniTask Initialize(TState state);
    }
}