using Core.APIGateway.Energy;
using Core.Presentation.Energy;
using Core.UseCase.Energy;
using VContainer;
using VContainer.Unity;

namespace Core.DI.ModuleInstaller
{
    public class EnergyModuleInstaller : IModuleInstaller
    {
        public void Register(IContainerBuilder builder)
        {
            builder.Register<EnergyPresenterFactory>(Lifetime.Singleton);
            builder.Register<EnergyAPIGateway>(Lifetime.Singleton);
            builder.RegisterComponentOnNewGameObject<EnergyUseCase>(Lifetime.Singleton, nameof(EnergyUseCase))
                .DontDestroyOnLoad();
        }
    }
}