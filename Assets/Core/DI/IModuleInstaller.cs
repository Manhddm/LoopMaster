using VContainer;

namespace Core.DI
{
    public interface IModuleInstaller
    {
        void Register(IContainerBuilder builder);
    }
}