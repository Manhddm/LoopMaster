using System;
using System.Collections.Generic;
using LoopMaster.Core.Actor.Path;
using LoopMaster.Development.Scripts.Game.Boxs;
using R3;

namespace LoopMaster.Development.Scripts.Game.Session
{
    /// <summary>
    /// Sổ cái kế toán dung lượng đường ray và giữ chỗ lát cắt trên toàn bộ bản đồ và từng ray riêng biệt.
    /// Đảm bảo nguyên tắc bảo toàn: bất kỳ thay đổi nào trên từng ray đều được phản ánh đồng bộ lên tổng dung lượng.
    /// </summary>
    public sealed class RoadLedger
    {
        private PathLane[] _lanes = Array.Empty<PathLane>();
        private readonly Dictionary<PathRuntime, PathLane> _laneByPath = new();

        public int RoadCapacity { get; private set; }
        public ReactiveProperty<int> RoadOccupied { get; } = new(0);
        public int RoadReserved { get; private set; }
        public int RoadAvailable => RoadCapacity - RoadOccupied.Value - RoadReserved;

        public void AddCapacity(int additional)
        {
            RoadCapacity = checked(RoadCapacity + additional);
        }

        public ReadOnlySpan<PathLane> Lanes => _lanes;
        public int LaneCount => _lanes.Length;

        public void Initialize(PathRuntime[] paths, int capacity)
        {
            if (paths == null) throw new ArgumentNullException(nameof(paths));
            RoadCapacity = capacity;
            RoadOccupied.Value = 0;
            RoadReserved = 0;

            _lanes = new PathLane[paths.Length];
            _laneByPath.Clear();
            for (int i = 0; i < paths.Length; i++)
            {
                var lane = new PathLane(paths[i]);
                _lanes[i] = lane;
                _laneByPath[paths[i]] = lane;
            }
        }

        public PathLane GetLane(int index) => _lanes[index];

        public PathLane GetLane(PathRuntime path)
        {
            if (path != null && _laneByPath.TryGetValue(path, out var lane))
                return lane;
            return null;
        }

        public void Reserve(PathRuntime path, int amount)
        {
            if (amount <= 0) return;
            var lane = GetLane(path);
            if (lane != null) lane.Reserved += amount;
            RoadReserved += amount;
        }

        public void PromoteReservedToOccupied(PathRuntime path)
        {
            var lane = GetLane(path);
            if (lane != null)
            {
                lane.Reserved--;
                lane.Occupied++;
            }
            RoadReserved--;
            RoadOccupied.Value++;
        }

        public void ReleaseOccupied(PathRuntime path)
        {
            var lane = GetLane(path);
            if (lane != null) lane.Occupied--;
            RoadOccupied.Value--;
        }

        public void CancelReserved(PathRuntime path, int amount = 1)
        {
            if (amount <= 0) return;
            var lane = GetLane(path);
            if (lane != null) lane.Reserved -= amount;
            RoadReserved -= amount;
        }

        public void Reset()
        {
            for (int i = 0; i < _lanes.Length; i++)
            {
                _lanes[i].Reset();
            }
            _lanes = Array.Empty<PathLane>();
            _laneByPath.Clear();
            RoadCapacity = 0;
            RoadOccupied.Value = 0;
            RoadReserved = 0;
        }

        public void ValidateInvariants(IReadOnlyList<Box> boxes, IReadOnlyList<Slice> slices)
        {
            int roadOccupied = 0, roadReserved = 0;
            for (int p = 0; p < _lanes.Length; p++)
            {
                int occupied = 0, reserved = 0;
                var lane = _lanes[p];
                var path = lane.Path;

                for (int b = 0; b < boxes.Count; b++)
                {
                    if (boxes[b].Path == path)
                        reserved += boxes[b].PendingEmission;
                }

                for (int s = 0; s < slices.Count; s++)
                {
                    var slice = slices[s];
                    if (slice.Path != path) continue;
                    if (slice.Location == SliceLocation.OnPath) occupied++;
                    else if (slice.Location == SliceLocation.Emitting) reserved++;
                }

                if (occupied != lane.Occupied || reserved != lane.Reserved)
                    throw new InvalidOperationException($"Path occupancy/reservation mismatch for path {p}: occupied={occupied}/{lane.Occupied}, reserved={reserved}/{lane.Reserved}");

                roadOccupied += occupied;
                roadReserved += reserved;
            }

            if (roadOccupied != RoadOccupied.Value || roadReserved != RoadReserved || RoadAvailable < 0)
                throw new InvalidOperationException($"Level road capacity/reservation mismatch: occupied={roadOccupied}/{RoadOccupied.Value}, reserved={roadReserved}/{RoadReserved}, available={RoadAvailable}");
        }
    }
}
