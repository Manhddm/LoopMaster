using Core.Domain.Lobby.Home;
using VContainer;

namespace Core.Presentation.Lobby.Home
{
    public class HomePresenterFactory
    {
        private readonly IObjectResolver _resolver;

        public HomePresenterFactory(IObjectResolver resolver)
        {
            _resolver = resolver;
        }
        
        public HomePresenter Create(HomeSheet view, IHomeAnimation homeAnimation)
        {
            var presenter = new HomePresenter(view, homeAnimation);
            _resolver.Inject(presenter);
            return presenter;
        }
    }
}