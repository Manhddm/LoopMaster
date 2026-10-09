using LoopMaster.Development.Scripts.Game.Cubes;
using LoopMaster.Scripts.Pools;
using VContainer;

namespace LoopMaster.Development.Scripts.Game.Pool
{
    public class CubePool : BaseGameObjectPool<Cube>
    {
        public CubePool(IObjectResolver resolver, Cube prefab) : base(resolver, prefab)
        {
        }
    }
}