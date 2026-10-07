using LoopMaster.Core.Actor.Slice;
using LoopMaster.Core.Domain.Factory;

namespace LoopMaster.Development.Scripts.Game.Factory.Slice
{
    public interface ISliceFactory : IFactory<SliceRuntime, Game.Slice>
    {
        void Prewarm(int count);
    }
}
