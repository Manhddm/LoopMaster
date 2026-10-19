using VitalRouter;

namespace Core.Domain.Commands
{
    public struct EarnCurrencyCommand : ICommand
    {
        public string Currency;
        public double Volume;
        public string Position;
    }
    public struct SpendCurrencyCommand : ICommand
    {
        public string Currency;
        public double Volume;
        public string Position;
    }
}