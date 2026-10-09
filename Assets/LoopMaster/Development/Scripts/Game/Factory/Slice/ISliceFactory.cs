using LoopMaster.Core.Domain.Factory;

namespace LoopMaster.Development.Scripts.Game.Factory.Slice
{
    public interface ISliceFactory : IFactory<int, Game.Slice>
    {
        Game.Slice Create(int type);
        void Configure(Game.Slice slice, int type);
        void Prewarm(int count);
    }
}
