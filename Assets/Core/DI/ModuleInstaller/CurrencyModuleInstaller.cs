using Core.APIGateway.Currency;
using Core.Domain.Currency;
using Core.Presentation.Currency;
using Core.Repository.Currency;
using Core.UseCase.Currency;
using VContainer;

namespace Core.DI.ModuleInstaller
{
    public class CurrencyModuleInstaller : IModuleInstaller
    {
        public void Register(IContainerBuilder builder)
        {
            builder.RegisterSelfAsEntryPoint<CurrencyRepository>().As<ICurrencyRepository>();
            builder.Register<CurrencyAPIGateway>(Lifetime.Singleton);
            builder.Register<CurrencyUseCase>(Lifetime.Singleton);
            builder.Register<CurrencyPresenterFactory>(Lifetime.Singleton);
        }
    }
}