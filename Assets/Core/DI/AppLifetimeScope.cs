using Core.APIGateway.Level;
using Core.Presentation.Shared;
using Core.UseCase.Level;
using UnityEngine;
using VContainer;
using VContainer.Unity;
using VitalRouter;

namespace Core.DI
{
    public class AppLifetimeScope : LifetimeScope
    {
        [SerializeField] private UINavigatorInstaller uiNavigatorInstaller;
        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterInstance(new Router())
                .AsImplementedInterfaces();
            builder.RegisterModuleInstallerAsset(uiNavigatorInstaller);
            builder.Register<TransitionService>(Lifetime.Singleton);
            builder.RegisterModuleInstaller<Core.DI.ModuleInstaller.BoosterModuleInstaller>();
            builder.RegisterModuleInstaller<Core.DI.ModuleInstaller.CurrencyModuleInstaller>();
            builder.Register<LevelAPIGateway>(Lifetime.Singleton);
            builder.RegisterSelfAsEntryPoint<LevelUseCase>();
        }
    }
}
