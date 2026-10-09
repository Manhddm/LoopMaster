namespace LoopMaster.Development.Scripts.Game.Factory.Slice
{
    public interface ISliceFactory
    {
        Game.Slice Create();
        void Configure(Game.Slice slice, int type);
        void Prewarm(int count);
    }
}
