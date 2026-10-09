using System;
using UnityEngine;
using uPools;
using VContainer;
using VContainer.Unity;

namespace LoopMaster.Scripts.Pools
{
    public class BaseGameObjectPool<T> : ObjectPoolBase<T>, IDisposable where T : Component, IReturnable<T>
    {
        private readonly IObjectResolver _resolver;
        private readonly T _prefab;
        private readonly Transform _poolParent;
        private int _leasedCount;
        
        public Transform PoolParent => _poolParent;
        public BaseGameObjectPool(IObjectResolver resolver, T prefab)
        {
            if (prefab == null)
                throw new MissingReferenceException($"Prefab of type {typeof(T).Name} is null. Please provide a valid prefab.");
            
            _resolver = resolver;
            _prefab = prefab;
            
            var gObject = new GameObject($"{prefab.name} Pool");
            gObject.SetActive(false);
            _poolParent = gObject.transform;
        }
        public new void Prewarm(int count)
        {
            // Returning source cubes must not grow the stack during gameplay.
            // Unity 2022's Stack has no EnsureCapacity. Temporary null slots grow only
            // its backing buffer, then are removed without changing cached actor order.
            int extraSlots = checked(_leasedCount + count);
            for (int i = 0; i < extraSlots; i++) stack.Push(null);
            for (int i = 0; i < extraSlots; i++) stack.Pop();
            base.Prewarm(count);
        }

        protected override T CreateInstance()
        {
            var instance = _resolver.Instantiate(_prefab);
            instance.ReturnAction = ReturnToPool;
            instance.transform.SetParent(null);
            // uPools skips OnRent for its empty-stack path.
            OnRent(instance);
            if (instance is IPoolCallbackReceiver receiver) receiver.OnRent();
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
                UnityEngine.Object.Destroy(instance.gameObject);
            }
        }

        protected override void OnRent(T instance)
        {
            _leasedCount++;
            instance.transform.SetParent(null);
            instance.gameObject.SetActive(true);
        }

        protected override void OnReturn(T instance)
        {
            _leasedCount--;
            instance.transform.SetParent(_poolParent);
            instance.gameObject.SetActive(false);
        }

        public new void Dispose()
        {
            if (IsDisposed) return;
            base.Dispose();
            if (_poolParent != null) UnityEngine.Object.Destroy(_poolParent.gameObject);
        }
    }
}
