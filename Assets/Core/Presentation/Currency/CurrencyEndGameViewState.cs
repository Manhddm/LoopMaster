using MXEngine.MXEngine.MVP;

namespace Core.Presentation.Currency
{
    public class CurrencyEndGameViewState : ViewState
    {
        public CurrencyViewState GoldViewState { get; } = new ();
        public bool CanShowEnergy;
    }
}