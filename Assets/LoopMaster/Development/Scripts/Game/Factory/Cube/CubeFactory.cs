using System;
using System.Collections.Generic;
using LoopMaster.Core.Actor.Cube;
using LoopMaster.Development.Scripts.Game.Pool;
using LoopMaster.Scripts.Pools;
using LoopMaster.Scripts.Util;
using R3;
using VContainer;

namespace LoopMaster.Development.Scripts.Game.Factory.Cube
{
    public class CubeFactory : ICubeFactory, IDisposable
    {
        private readonly IObjectResolver _resolver;
        private readonly GameAssetConfig _gameAssetConfig;
        private readonly CubePool _cubePool;
        private DisposableBag _bag;
        
        
        public CubeFactory(IObjectResolver resolver, GameAssetConfig gameAssetConfig, CubePool cubePool)
        {
            _resolver = resolver;
            _gameAssetConfig = gameAssetConfig;
            _cubePool = cubePool;
        }
        public Game.Cube Create(CubeData cubeData)
        {
            var cube = _cubePool.Rent();
            var materialEntry = _gameAssetConfig.GetMaterialEntry(cubeData.Type);
            if (cubeData.IsSecret == 1)
            {
                cube.IsSecret.Value = true;
                _gameAssetConfig.TryGetCubeSecretMaterial(cubeData.Type, out var secretMaterial);
                cube.Material = secretMaterial;
                cube.SetIcon(_gameAssetConfig.GetSpriteSecret());
            }
            else
            {
                cube.IsSecret.Value = false;
                cube.Material = materialEntry.Material;
                cube.SetIcon(materialEntry.Sprite);
            }
            cube.SetRealMaterial(materialEntry.Material);
            cube.SetRealSprite(materialEntry.Sprite);
            return cube;
        }

        public void Dispose()
        {
            _bag.Dispose();
            
        }
    }
}