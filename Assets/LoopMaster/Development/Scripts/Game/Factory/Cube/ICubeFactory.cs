using LoopMaster.Core.Actor.Cube;
using LoopMaster.Core.Domain.Factory;

namespace LoopMaster.Development.Scripts.Game.Factory.Cube
{
    public interface ICubeFactory : IFactory<CubeData, Cubes.Cube>
    {
        Cubes.Cube Create(CubeRunTime runtime);
        void Prewarm(int count);
        void Configure(Cubes.Cube cube, CubeRunTime runtime);
    }
}
