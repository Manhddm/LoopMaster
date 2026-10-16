using System;
using Core.Domain.Shared;
using Cysharp.Threading.Tasks;
using UnityEngine.AddressableAssets;
using VContainer.Unity;

namespace Core.Repository.Shared
{
    public abstract class BaseRepository<TType, TData, TDatabase> : IDisposable, IInitializable,
        IMasterRepository<TDatabase> where TDatabase : IMasterDatabase<TType, TData>
    {
        private TDatabase _database;
        private bool _isInitialized;

        public abstract string AddressPath { get; }

        public void Initialize()
        {
            InitializeAsync().Forget();
        }

        public void Dispose()
        {
            Addressables.Release(_database);
        }

        public async UniTask InitializeAsync()
        {
            _database = await Addressables.LoadAssetAsync<TDatabase>(AddressPath);
            _isInitialized = true;
        }

        public TDatabase Get()
        {
            return _database;
        }

        public async UniTask<TDatabase> GetAsync()
        {
            if (!_isInitialized)
            {
                await UniTask.WaitUntil(() => _isInitialized);
            }

            return _database;
        }
    }
}