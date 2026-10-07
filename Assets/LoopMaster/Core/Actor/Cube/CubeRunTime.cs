using LoopMaster.Core.Actor.Slice;

namespace LoopMaster.Core.Actor.Cube
{
    public class CubeRunTime
    {
        public int Id { get; }
        public int Type { get; private set; }
        public int ColorId => Type > 200 && Type < 300 ? Type - 200 :
            Type > 100 && Type < 200 ? Type - 100 : Type;
        public int Size { get; internal set; }
        public int SliceCount { get; internal set; }
        public float FillRatio => SliceCount / (float)SliceRuntime.PerCube;
        public bool IsSecret { get; set; }
        public int NumLock { get; set; }
        public bool IsFixed { get; private set; }
        public int GroupKeyId { get; private set; }
        public CubeLocation Location { get; internal set; }
        public int SourceBoxId { get; internal set; }
        public float Distance { get; internal set; }
        public float ReceiveTime { get; internal set; }
        public float Travelled { get; internal set; }

        public int BoxId { get; set; }
        public int PathId { get; set; } = -1;
        public int SlotIndex { get; set; } = -1;

        public CubeRunTime(int id, int boxId, CubeData data, int size = 1)
        {
            Id = id;
            Reset(boxId, data.Type, size);
            IsSecret = data.IsSecret == 1;
            NumLock = data.NumLock;
            IsFixed = data.IsFixed == 1;
            GroupKeyId = data.GroupKeyId;
        }

        internal CubeRunTime(int id) { Id = id; }

        internal void Reset(int boxId, int type, int size)
        {
            BoxId = boxId;
            Type = type;
            Size = size;
            SliceCount = SliceRuntime.PerCube;
            IsSecret = false;
            NumLock = 0;
            IsFixed = false;
            GroupKeyId = 0;
            PathId = -1;
            SlotIndex = -1;
            Location = CubeLocation.InBox;
            ReceiveTime = 0;
            Travelled = 0;
        }
    }

    public enum CubeLocation { Inactive, InBox, OnPath, Receiving, Completed }
}
