using Core.APIGateway.Booster;
using Core.Repository.Booster;
using Core.UseCase.Booster;
using VContainer;

namespace Core.DI.ModuleInstaller
{
    public class BoosterModuleInstaller : IModuleInstaller
    {
        public void Register(IContainerBuilder builder)
        {
            // builder.RegisterSelfAsEntryPoint<BuyBoosterRepository>();
            builder.RegisterSelfAsEntryPoint<BoosterRepository>().As<Core.Domain.Booster.IBoosterRepository>();
            builder.Register<BoosterAPIGateway>(Lifetime.Singleton);
            builder.Register<BoosterUseCase>(Lifetime.Singleton);
        }
    }
}
