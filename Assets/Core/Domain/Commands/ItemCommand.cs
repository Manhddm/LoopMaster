
using VitalRouter;

namespace Core.Domain.Commands
{
    public class EarnItemCommand : ICommand
    {
        public string Id;
        public double Volume;
        public string Position;
    }

    public class SpendItemCommand : ICommand
    {
        public string Id;
        public double Volume;
        public string Position;
    }
}