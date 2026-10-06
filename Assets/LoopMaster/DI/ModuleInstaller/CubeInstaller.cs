using LoopMaster.Development.Scripts.Game;
using LoopMaster.Development.Scripts.Game.Factory.Cube;
using LoopMaster.Development.Scripts.Game.Pool;
using UnityEngine;
using VContainer;

namespace LoopMaster.DI.ModuleInstaller
{
    [CreateAssetMenu(fileName = "CubeInstaller", menuName = "LoopMaster/CubeInstaller")]
    public class CubeInstaller : ScriptableObject, IModuleInstaller
    {
        [SerializeField] private Cube cubePrefab;
        public void Register(IContainerBuilder builder)
        {
            builder.Register<CubePool>(Lifetime.Scoped).WithParameter(cubePrefab);
            builder.Register<CubeFactory>(Lifetime.Scoped).AsImplementedInterfaces();
        }
    }
}