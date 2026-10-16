using Core.DI;
using LoopMaster.Development.Scripts.Game.Boxs;
using LoopMaster.Development.Scripts.Game.Factory.Box;
using LoopMaster.Development.Scripts.Util;
using UnityEngine;
using VContainer;

namespace LoopMaster.DI.ModuleInstaller
{
    [CreateAssetMenu(fileName = "BoxInstaller", menuName = "LoopMaster/BoxInstaller")]
    public class BoxInstaller : ScriptableObject, IModuleInstaller
    {
        [SerializeField] private BoxLock boxLockPrefab;
        [SerializeField] private ColorLockAsset colorLockAsset;
        public void Register(IContainerBuilder builder)
        {
            builder.RegisterInstance(colorLockAsset);
            builder.RegisterInstance(boxLockPrefab);
            builder.Register<BoxLockFactory>(Lifetime.Scoped).AsImplementedInterfaces();
        }
    }
}