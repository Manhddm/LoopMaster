using Core.APIGateway.Level;
using Core.DI.ModuleInstaller;
using Core.Presentation.Shared;
using Core.UseCase.Level;
using Core.UseCase.Setting;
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
            
            builder.RegisterModuleInstaller<LobbyModuleInstaller>();
            builder.RegisterModuleInstaller<CurrencyModuleInstaller>();
            builder.RegisterModuleInstaller<EnergyModuleInstaller>();
            builder.RegisterModuleInstaller<BoosterModuleInstaller>();
            
            builder.Register<TransitionService>(Lifetime.Singleton);
            builder.Register<ISettingService, SettingService>(Lifetime.Singleton);
            builder.Register<LevelAPIGateway>(Lifetime.Singleton);
            builder.RegisterSelfAsEntryPoint<LevelUseCase>();
        }
    }
}
