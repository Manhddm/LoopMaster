using LoopMaster.Core.Actor.Box;

namespace LoopMaster.Core.Actor.Slice
{
    public class SliceRuntime
    {
        public const int PerCube = 10;
        public int Id { get; }
        public int Type;
        public int ColorId => Type > 200 ? Type - 200 : Type > 100 ? Type - 100 : Type;
        public int PathId { get; internal set; } = -1;
        public int SourceBoxId { get; internal set; } = -1;
        public float Distance { get; internal set; }
        public float Travelled { get; internal set; }
        public float ReceiveTime { get; internal set; }
        public float EmissionTime { get; internal set; }
        public int SlotIndex { get; internal set; }
        public SliceLocation Location { get; internal set; }
        public BoxRuntime BoxRuntime;
        public bool IsMoved;
        internal long GatePassOrder;

        public SliceRuntime() { }
        internal SliceRuntime(int id) { Id = id; }

        internal void Emit(int type, int sourceBoxId, int pathId, float distance)
        {
            Type = type;
            SourceBoxId = sourceBoxId;
            PathId = pathId;
            Distance = distance;
            Travelled = ReceiveTime = EmissionTime = 0;
            BoxRuntime = null;
            GatePassOrder = 0;
            IsMoved = true;
            Location = SliceLocation.OnPath;
        }

        internal void BeginEmission(int type, int sourceBoxId, int pathId, float distance, int slotIndex)
        {
            Emit(type, sourceBoxId, pathId, distance);
            SlotIndex = slotIndex;
            Location = SliceLocation.Emitting;
        }
    }

    public enum SliceLocation { Inactive, OnPath, Receiving, Emitting }
}
