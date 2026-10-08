using System;
using LoopMaster.Core.Actor.Slice;
using LoopMaster.Development.Scripts.Game.Pool;
using LoopMaster.Development.Scripts.Util;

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
        public Game.Slice Create(SliceRuntime data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            var materialEntry = _gameAssetConfig.GetMaterialEntry(data.Type);
            if (materialEntry.Material == null)
                throw new InvalidOperationException($"Material for slice type {data.Type} is not set in GameAssetConfig.");
            var slice = _slicePool.Rent();
            slice.SetMaterial(materialEntry.Material);
            slice.SliceRuntime = data;
            return slice;
        }

        public void Prewarm(int count)
        {
            int missing = count - _slicePool.Count;
            if (missing > 0) _slicePool.Prewarm(missing);
        }
    }
}
