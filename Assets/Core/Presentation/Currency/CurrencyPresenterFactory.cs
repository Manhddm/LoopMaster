using System;
using Core.Domain.Currency;
using VContainer;

namespace Core.Presentation.Currency
{
    public class CurrencyPresenterFactory
    {
        private readonly IObjectResolver _resolver;

        public CurrencyPresenterFactory(IObjectResolver resolver)
        {
            _resolver = resolver;
        }
        

        public CurrencyPresenter Create(CurrencyView view, CurrencyType type, Action addAction = null)
        {
            var presenter =  new CurrencyPresenter(view, type, addAction);
            _resolver.Inject(presenter);
            return presenter;
        }
    }
}