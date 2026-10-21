using Core.Domain.Lobby.Home;
using Core.Presentation.Lobby.Home;
using Core.Repository.Lobby.Home;
using VContainer;
using VContainer.Unity;

namespace Core.DI.ModuleInstaller
{
    public class LobbyModuleInstaller : IModuleInstaller
    {
        public void Register(IContainerBuilder builder)
        {
            // builder.RegisterSelfAsEntryPoint<UnlockItemRepository>();
            builder.Register<HomeAnimationRepository>(Lifetime.Singleton)
                .As<IHomeAnimationRepository>();
            // builder.Register<OfferUseCase>(Lifetime.Singleton);
            builder.Register<HomePresenterFactory>(Lifetime.Singleton);
            // builder.Register<LobbyShopPresenterFactory>(Lifetime.Singleton);
            // builder.Register<MiniShopTabPresenterFactory>(Lifetime.Singleton);
            // builder.RegisterEntryPoint<LiveOpRepository>(Lifetime.Singleton);
        }
    }
}