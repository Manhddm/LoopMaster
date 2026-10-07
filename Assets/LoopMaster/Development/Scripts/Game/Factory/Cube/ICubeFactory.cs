using LoopMaster.Core.Actor.Cube;
using LoopMaster.Core.Domain.Factory;

namespace LoopMaster.Development.Scripts.Game.Factory.Cube
{
    public interface ICubeFactory : IFactory<CubeData, Game.Cube>
    {
        Game.Cube Create(CubeRunTime runtime);
        void Prewarm(int count);
        void Configure(Game.Cube cube, CubeRunTime runtime);
    }
}
