using VContainer;
using VContainer.Unity;
using UnityEngine;
using LoopMaster.Development.Scripts.Lobby;

public class LobbyLifetimeScope : LifetimeScope
{
    [SerializeField] private LobbyEntryPoint entryPoint;
    [SerializeField] private Core.DI.AppLifeTimeScopeAutoBuild bootstrap;
    protected override void Awake()
    {
        bootstrap.GetOrCreateRootLifetimeScopeInstance();
        base.Awake();
    }
    protected override void Configure(IContainerBuilder builder)
    {
        builder.RegisterComponent(entryPoint);
    }
}
