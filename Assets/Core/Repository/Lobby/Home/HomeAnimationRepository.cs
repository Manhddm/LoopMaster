using System;
using Core.Domain.Lobby.Home;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace Core.Repository.Lobby.Home
{
    public class HomeAnimationRepository : IHomeAnimationRepository, IDisposable
    {
        private IHomeAnimation _homeAnimation;
        // private AsyncOperationHandle<GameObject> _operationHandle;
        // private GameObject _homeGameObject;
        private bool _isInitialized;

        public async UniTask InitializeAsync()
        {
            if (_isInitialized)
                return;
            // _operationHandle = Addressables.InstantiateAsync("EntryMap");
            // _homeGameObject = await _operationHandle;
            // _homeAnimation = _homeGameObject.GetComponent<IHomeAnimation>();
            _isInitialized = true;
        }

        public IHomeAnimation Get() => _homeAnimation;

        public async UniTask<IHomeAnimation> GetAsync()
        {
            await UniTask.WaitUntil(() => _isInitialized);
            return _homeAnimation;
        }

        public void Dispose()
        {
            // Addressables.ReleaseInstance(_homeGameObject);
            // if (_operationHandle.IsValid())
            // {
            //     Addressables.ReleaseInstance(_operationHandle);
            // }
        }
    }
}