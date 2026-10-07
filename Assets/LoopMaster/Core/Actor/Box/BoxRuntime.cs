using LoopMaster.Core.Actor.Cube;

namespace LoopMaster.Core.Actor.Box
{
    public sealed class BoxRuntime
    {
        internal readonly int[] CubeIds;
        public int Id { get; }
        public int Capacity { get; }
        public int Count { get; internal set; }
        public int Occupied { get; internal set; }
        public int Reserved { get; internal set; }
        public int ReservedColor { get; internal set; }
        public int Available => Capacity - Occupied - Reserved;
        public int PathId { get; }
        public float PortDistance { get; }
        public bool IsEnterOnly { get; }
        public bool HasUnsupportedRules { get; }
        public bool IsCompleted { get; internal set; }
        public BoxState State => IsCompleted ? BoxState.Completed : Reserved > 0 ? BoxState.OnPush : BoxState.Free;
        public bool CanSend => !IsCompleted && !HasUnsupportedRules && !IsEnterOnly && Reserved == 0 && Count > 0;
        public bool CanReceive => !IsCompleted && !HasUnsupportedRules && Available > 0;
        public int GetCubeId(int index) => index >= 0 && index < Count ? CubeIds[index] : -1;

        internal BoxRuntime(int id, BoxData data, int capacity, BoxRoute route, bool groupBlocked)
        {
            Id = id;
            Capacity = capacity;
            CubeIds = new int[capacity];
            PathId = route.PathId;
            PortDistance = route.Distance;
            IsEnterOnly = data.IsEnterOnly != 0;
            HasUnsupportedRules = groupBlocked || data.BoxType == BoxType.Single ||
                data.LockColor != 0 || data.NumLock != 0 || data.LimitedColor != 0 ||
                data.IsAdjacentLocked != 0 || (data.MultiColorLock != null && data.MultiColorLock.Count > 0) ||
                (data.LinkedCubes != null && data.LinkedCubes.Count > 0);
            if (data.Cubes != null)
                for (int i = 0; i < data.Cubes.Count; i++)
                    if (data.Cubes[i].NumLock != 0 || data.Cubes[i].GroupKeyId != 0 || data.Cubes[i].Type > 200)
                        HasUnsupportedRules = true;
        }

        internal int ReceiveColor(CubeRunTime[] cubes) => Reserved > 0 ? ReservedColor :
            Count > 0 ? cubes[CubeIds[Count - 1]].ColorId : 0;
    }

    public readonly struct BoxRoute
    {
        public readonly int PathId;
        public readonly float Distance;
        public BoxRoute(int pathId, float distance) { PathId = pathId; Distance = distance; }
    }

    public enum BoxState { Free, OnPopup, OnPush, OnUnlocking, Completed }
}
