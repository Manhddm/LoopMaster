using LoopMaster.Development.Scripts.Game.Cubes;
using LoopMaster.Scripts.Pools;
using VContainer;

namespace LoopMaster.Development.Scripts.Game.Pool
{
    public class CubeFinishPool : BaseGameObjectPool<CubeFinish>
    {
        public CubeFinishPool(IObjectResolver resolver, CubeFinish prefab) : base(resolver, prefab)
        {
        }
    }
}