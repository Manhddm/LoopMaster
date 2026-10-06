using System;

namespace LoopMaster.Scripts.Pools
{
    public interface IReturnable
    {
        void ReturnToPool();
    }
    public interface IReturnable<T> : IReturnable
    {
        Action<T> ReturnAction { get; set; }
    }
}