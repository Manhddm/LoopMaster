using LoopMaster.Core.Domain.Factory;
using UnityEngine;

namespace LoopMaster.Development.Scripts.Game.Factory.Cube
{
    public interface ICubeFinishFactory : IFactory<Vector3, Vector3, int, Cubes.CubeFinish>
    {
        void Prewarm(int count);
    }
}