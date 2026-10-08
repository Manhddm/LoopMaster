using LoopMaster.Development.Scripts.Game.Cubes;
using LoopMaster.Development.Scripts.Game.Pool;
using LoopMaster.Development.Scripts.Util;
using UnityEngine;

namespace LoopMaster.Development.Scripts.Game.Factory.Cube
{
    public class CubeFinishFactory : ICubeFinishFactory
    {
        private readonly CubeFinishPool _cubeFinishPool;
        private readonly GameAssetConfig _gameAssetConfig;
        public CubeFinishFactory(CubeFinishPool cubeFinishPool, GameAssetConfig gameAssetConfig)
        {
            _cubeFinishPool = cubeFinishPool;
            _gameAssetConfig = gameAssetConfig;
        }
        public CubeFinish Create(Vector3 position, Vector3 rotation, int colorId)
        {
            _gameAssetConfig.TryGetMaterial(colorId, out var material);
            var cubeFinish = _cubeFinishPool.Rent();
            cubeFinish.SetMaterial(material);
            cubeFinish.transform.position = position;
            cubeFinish.transform.rotation = Quaternion.Euler(rotation);
            return cubeFinish;
        }

        public void Prewarm(int count)
        {
            int missing = count - _cubeFinishPool.Count;
            if (missing > 0) _cubeFinishPool.Prewarm(missing);
        }
    }
}