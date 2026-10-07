using VContainer;

namespace LoopMaster.DI
{
    public interface IModuleInstaller
    {
        void Register(IContainerBuilder builder);
    }
}