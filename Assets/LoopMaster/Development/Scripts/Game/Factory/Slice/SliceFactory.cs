using System;
using LoopMaster.Development.Scripts.Game.Pool;
using LoopMaster.Development.Scripts.Util;
using Unity.VisualScripting.Dependencies.NCalc;

namespace LoopMaster.Development.Scripts.Game.Factory.Slice
{
    public class SliceFactory : ISliceFactory
    {
        private readonly SlicePool _slicePool;
        private readonly GameAssetConfig _gameAssetConfig;
        public SliceFactory(SlicePool slicePool, GameAssetConfig gameAssetConfig)
        {
            _slicePool = slicePool;
            _gameAssetConfig = gameAssetConfig;
        }

        public Game.Slice Create(int type)
        {
            var slice = _slicePool.Rent();
            Configure(slice, type);
            return slice;
        }

        public void Configure(Game.Slice slice, int type)
        {
            var entry = _gameAssetConfig.GetMaterialEntry(type);
            if (entry.Material == null)
                throw new InvalidOperationException($"Material for slice type {type} is not set in GameAssetConfig.");
            slice.SetMaterial(entry.Material);
        }

        public void Prewarm(int count)
        {
            int missing = count - _slicePool.Count;
            if (missing > 0) _slicePool.Prewarm(missing);
        }
    }
}
