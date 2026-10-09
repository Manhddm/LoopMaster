using System;
using LoopMaster.Core.Actor.Cube;
using LoopMaster.Development.Scripts.Game.Cubes;
using LoopMaster.Development.Scripts.Game.Pool;
using LoopMaster.Development.Scripts.Util;

namespace LoopMaster.Development.Scripts.Game.Factory.Cube
{
    public class CubeFactory : ICubeFactory
    {
        private readonly GameAssetConfig _gameAssetConfig;
        private readonly CubePool _cubePool;
        
        
        public CubeFactory(GameAssetConfig gameAssetConfig, CubePool cubePool)
        {
            _gameAssetConfig = gameAssetConfig;
            _cubePool = cubePool;
        }
        public Cubes.Cube Create(CubeData cubeData)
        {
            if (cubeData == null) throw new ArgumentNullException(nameof(cubeData));
            var cube = Create(cubeData.Type);
            cube.Initialize(cubeData);
            return cube;
        }

        public void Prewarm(int count)
        {
            int missing = count - _cubePool.Count;
            _cubePool.Prewarm(Math.Max(0, missing));
        }

        public Cubes.Cube Create(int type, Map.MapBuilder layout = null)
        {
            var materialEntry = _gameAssetConfig.GetMaterialEntry(type);
            if (materialEntry.Material == null)
                throw new InvalidOperationException($"No cube material configured for type {type}.");
            var cube = _cubePool.Rent();
            _gameAssetConfig.TryGetCubeSecretMaterial(type, out var secretMaterial);
            cube.Configure(materialEntry.Material, materialEntry.Sprite, secretMaterial,
                _gameAssetConfig.GetSpriteSecret(), false);
            cube.Initialize(type, layout);
            return cube;
        }
    }
}
