using VContainer;
using VContainer.Unity;

namespace Core.Presentation.Splash
{
    public class SplashLifetimeScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            // MessagePackSerializer.DefaultOptions = MessagePackSerializerOptions.Standard.WithResolver(UnityResolver.InstanceWithStandardResolver);
            // builder.RegisterEntryPoint<LoadExtra>();
        }
    }
}