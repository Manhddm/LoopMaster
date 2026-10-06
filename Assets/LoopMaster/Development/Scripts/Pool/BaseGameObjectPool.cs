using UnityEngine;
using uPools;
using VContainer;
using VContainer.Unity;

namespace LoopMaster.Scripts.Pools
{
    public class BaseGameObjectPool<T> : ObjectPoolBase<T> where T : Component, IReturnable<T>
    {
        private readonly IObjectResolver _resolver;
        private readonly T _prefab;
        private readonly Transform _poolParent;
        
        public Transform PoolParent => _poolParent;
        public BaseGameObjectPool(IObjectResolver resolver, T prefab)
        {
            if (_prefab == null)
                throw new MissingReferenceException($"Prefab of type {typeof(T).Name} is null. Please provide a valid prefab.");
            
            _resolver = resolver;
            _prefab = prefab;
            
            var gObject = new GameObject($"{prefab.name} Pool");
            gObject.SetActive(false);
            _poolParent = gObject.transform;
        }
        protected override T CreateInstance()
        {
            var instance = _resolver.Instantiate(_prefab);
            instance.ReturnAction = ReturnToPool;
            instance.transform.SetParent(null);
            return instance;
        }

        private void ReturnToPool(T instance)
        {
            Return(instance);
        }

        protected override void OnDestroy(T instance)
        {
            if (instance != null)
            {
                Object.Destroy(instance.gameObject);
            }
        }

        protected override void OnRent(T instance)
        {
            instance.gameObject.SetActive(true);
            instance.transform.SetParent(null);
        }

        protected override void OnReturn(T instance)
        {
            instance.transform.SetParent(_poolParent);
        }
    }
}