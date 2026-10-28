using VitalRouter;

namespace Core.Domain.Commands
{
    public struct ActiveLobbyScreenCommand : ICommand
    {
        public int Level { get; set; }
        public bool IsWonLevel { get; set; }
    }
}