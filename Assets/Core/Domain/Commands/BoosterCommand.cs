using Core.Domain.Booster;
using VitalRouter;

namespace Core.Domain.Commands
{
    public struct ToggleBoosterCommand : ICommand
    {
        public BoosterType Type;
    }

    public struct CancelBoosterCommand : ICommand
    {
        public BoosterType Type;
    }
}
