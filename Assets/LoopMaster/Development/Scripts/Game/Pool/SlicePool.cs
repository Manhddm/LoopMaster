using LoopMaster.Scripts.Pools;
using VContainer;

namespace LoopMaster.Development.Scripts.Game.Pool
{
    public class SlicePool : BaseGameObjectPool<Slice>
    {
        public SlicePool(IObjectResolver resolver, Slice prefab) : base(resolver, prefab)
        {
        }
    }
}