using LoopMaster.Core.Actor.Cube;
using LoopMaster.Core.Domain.Factory;

namespace LoopMaster.Development.Scripts.Game.Factory.Cube
{
    public interface ICubeFactory : IFactory<CubeData, Cubes.Cube>
    {
        Cubes.Cube Create(int type, Map.MapBuilder layout = null);
        void Prewarm(int count);
    }
}
