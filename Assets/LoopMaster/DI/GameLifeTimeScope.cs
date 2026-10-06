using LoopMaster.Development.Scripts.Game.Map;
using LoopMaster.DI.ModuleInstaller;
using LoopMaster.Scripts.Input;
using LoopMaster.Scripts.Level;
using LoopMaster.Scripts.Map;
using LoopMaster.Scripts.Util;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace LoopMaster.DI
{
    public class GameLifeTimeScope : LifetimeScope
    {
        [SerializeField] private LevelDatabase levelDatabase;
        [SerializeField] private GameAssetConfig gameAssetConfig;
        [SerializeField] private MapBuilder mapBuilder;

        [SerializeField] private CubeInstaller cubeInstaller;
        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterModuleInstallerAsset(cubeInstaller);
            
            builder.RegisterInstance(levelDatabase);
            builder.RegisterInstance(gameAssetConfig);
            builder.RegisterComponent(mapBuilder);
            builder.Register<InputController>(Lifetime.Scoped).AsImplementedInterfaces();
        }
    }
}