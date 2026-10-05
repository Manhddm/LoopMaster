using LoopMaster.Scripts.Input;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace LoopMaster.Scripts.DI
{
    public class GameLifeTimeScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            builder.Register<InputController>(Lifetime.Scoped).AsImplementedInterfaces();
        }
    }
}