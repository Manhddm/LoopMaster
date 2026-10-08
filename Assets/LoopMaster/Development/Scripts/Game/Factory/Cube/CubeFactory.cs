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
        private readonly CubeFinishPool _cubeFinishPool;
        
        
        public CubeFactory(GameAssetConfig gameAssetConfig, CubePool cubePool, CubeFinishPool cubeFinishPool)
        {
            _gameAssetConfig = gameAssetConfig;
            _cubePool = cubePool;
            _cubeFinishPool = cubeFinishPool;
        }
        public Cubes.Cube Create(CubeData cubeData)
        {
            if (cubeData == null) throw new ArgumentNullException(nameof(cubeData));
            return Create(cubeData.Type, cubeData.IsSecret == 1);
        }

        public void Prewarm(int count)
        {
            int missing = count - _cubePool.Count;
            if (missing > 0) _cubePool.Prewarm(missing);
        }

        public Cubes.Cube Create(CubeRunTime runtime)
        {
            var cube = Create(runtime.Type, runtime.IsSecret);
            Configure(cube, runtime);
            return cube;
        }
        public CubeFinish CreateFinish(CubeRunTime runtime)
        {
            var cube = _cubeFinishPool.Rent();
            _gameAssetConfig.TryGetMaterial(runtime.ColorId, out var material);
            cube.SetMaterial(material);
            return cube;
        }

        public void Configure(Cubes.Cube cube, CubeRunTime runtime)
        {
            var entry = _gameAssetConfig.GetMaterialEntry(runtime.Type);
            _gameAssetConfig.TryGetCubeSecretMaterial(runtime.Type, out var secretMaterial);
            cube.Configure(entry.Material, entry.Sprite, secretMaterial, _gameAssetConfig.GetSpriteSecret(), runtime.IsSecret);
            cube.CubeRunTime = runtime;
            cube.SetSize(runtime.Size * runtime.FillRatio);
        }

        private Cubes.Cube Create(int type, bool isSecret)
        {
            var materialEntry = _gameAssetConfig.GetMaterialEntry(type);
            if (materialEntry.Material == null)
                throw new InvalidOperationException($"No cube material configured for type {type}.");
            var cube = _cubePool.Rent();
            _gameAssetConfig.TryGetCubeSecretMaterial(type, out var secretMaterial);
            cube.Configure(materialEntry.Material, materialEntry.Sprite, secretMaterial,
                _gameAssetConfig.GetSpriteSecret(), isSecret);
            return cube;
        }
    }
}
