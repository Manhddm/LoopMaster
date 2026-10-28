using UnityEngine;
using LoopMaster.Core.Domain.Factory;
using LoopMaster.Development.Scripts.Game.Boxs;

namespace LoopMaster.Development.Scripts.Game.Factory.Box
{
    public interface IBoxLockFactory : IFactory<Vector3, Vector3, int , BoxLock>
    {
    }
}