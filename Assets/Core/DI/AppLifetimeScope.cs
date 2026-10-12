using LoopMaster.Core.Shared;
using LoopMaster.DI;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Core.DI
{
    public class AppLifetimeScope : LifetimeScope
    {
        [SerializeField] private UINavigatorInstaller uiNavigatorInstaller;
        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterModuleInstallerAsset(uiNavigatorInstaller);
            builder.Register<TransitionService>(Lifetime.Singleton);
        }
    }
}