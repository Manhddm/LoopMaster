using LoopMaster.Development.Scripts.Lobby;
using UnityEngine;
using VContainer;
using VContainer.Unity;
using VitalRouter.VContainer;

namespace LoopMaster.DI
{
    public class LobbyLifetimeScope : LifetimeScope
    {
        [SerializeField] private LobbyEntryPoint entryPoint;
        [SerializeField] private global::Core.DI.AppLifeTimeScopeAutoBuild bootstrap;
        protected override void Awake()
        {
            bootstrap.GetOrCreateRootLifetimeScopeInstance();
            base.Awake();
        }
        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterVitalRouter(routing =>
            {
                routing.MapComponent(entryPoint);
            });
        }
    }
}
