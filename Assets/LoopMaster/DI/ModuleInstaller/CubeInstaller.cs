using Core.DI;
using LoopMaster.Development.Scripts.Game;
using LoopMaster.Development.Scripts.Game.Cubes;
using LoopMaster.Development.Scripts.Game.Factory.Cube;
using LoopMaster.Development.Scripts.Game.Factory.Slice;
using LoopMaster.Development.Scripts.Game.Pool;
using UnityEngine;
using VContainer;

namespace LoopMaster.DI.ModuleInstaller
{
    [CreateAssetMenu(fileName = "CubeInstaller", menuName = "LoopMaster/CubeInstaller")]
    public class CubeInstaller : ScriptableObject, IModuleInstaller
    {
        [SerializeField] private Cube cubePrefab;
        [SerializeField] private CubeFinish cubeFinishPrefab;
        [SerializeField] private Slice slicePrefab;
        public void Register(IContainerBuilder builder)
        {
            builder.Register<CubePool>(Lifetime.Scoped).WithParameter(cubePrefab);
            builder.Register<CubeFactory>(Lifetime.Scoped).AsImplementedInterfaces();
            
            builder.Register<CubeFinishPool>(Lifetime.Scoped).WithParameter(cubeFinishPrefab);
            builder.Register<CubeFinishFactory>(Lifetime.Scoped).AsImplementedInterfaces();

            builder.Register<SlicePool>(Lifetime.Scoped).WithParameter(slicePrefab);
            builder.Register<SliceFactory>(Lifetime.Scoped).AsImplementedInterfaces();
        }
    }
}
