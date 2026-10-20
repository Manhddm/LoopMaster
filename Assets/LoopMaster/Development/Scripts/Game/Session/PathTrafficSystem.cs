using System;
using System.Collections.Generic;
using LoopMaster.Core.Actor.Path;

namespace LoopMaster.Development.Scripts.Game.Session
{
    /// <summary>
    /// Điều phối lưu lượng giao thông của các lát cắt trên đường ray:
    /// - Quản lý leader-follower (lát phía trước và khoảng cách nối đuôi an toàn)
    /// - Giới hạn tốc độ trước cổng xả của khay đang phát lát (Emission Gate)
    /// - Lan truyền sóng giới hạn tốc độ từ lát đi trước tới các lát theo sau
    /// </summary>
    public sealed class PathTrafficSystem
    {
        public const float SliceSpacing = 0.15f;
        public const float DistanceTolerance = 0.00001f;

        private float[] _pathTravel = Array.Empty<float>();
        private float[] _leaderGap = Array.Empty<float>();
        private int[] _leaders = Array.Empty<int>();

        public ReadOnlySpan<float> AllowedTravel => _pathTravel;

        public float GetSliceAllowedTravel(int sliceIndex) => _pathTravel[sliceIndex];

        public void Initialize(int sliceCapacity)
        {
            _pathTravel = new float[sliceCapacity];
            _leaderGap = new float[sliceCapacity];
            _leaders = new int[sliceCapacity];
        }

        public void Reset()
        {
            _pathTravel = Array.Empty<float>();
            _leaderGap = Array.Empty<float>();
            _leaders = Array.Empty<int>();
        }

        public float LimitSliceTravelAtEmissionGate(Slice slice, float travel, RoadLedger road)
        {
            var path = slice.Path;
            var lane = road.GetLane(path);
            if (lane == null || lane.EmittingBox == null) return travel;
            var source = lane.EmittingBox;
            float toPort = path.Wrap(source.PortDistance - slice.Distance);
            if (toPort <= DistanceTolerance || slice.GatePassOrder == source.EmissionOrder) return travel;
            return Math.Min(travel, Math.Max(0, toPort - SliceSpacing * 3));
        }

        public void CalculateAllowedSliceTravel(IReadOnlyList<Slice> slices, RoadLedger road, float baseTravel)
        {
            int sliceCount = slices.Count;
            int count = 0;
            for (int i = 0; i < sliceCount; i++)
            {
                var slice = slices[i];
                _leaders[i] = -1;
                if (slice.Location != SliceLocation.OnPath)
                {
                    _pathTravel[i] = 0;
                    continue;
                }
                count++;
                var path = slice.Path;
                _pathTravel[i] = LimitSliceTravelAtEmissionGate(slice, baseTravel, road);
                float gap = path.Length;
                for (int j = 0; j < sliceCount; j++)
                {
                    var leader = slices[j];
                    if (j == i || leader.Location != SliceLocation.OnPath || leader.Path != slice.Path) continue;
                    float candidate = path.Wrap(leader.Distance - slice.Distance);
                    if (candidate <= DistanceTolerance && j > i) continue;
                    if (candidate >= gap) continue;
                    gap = candidate;
                    _leaders[i] = j;
                }
                _leaderGap[i] = Math.Max(0, gap - SliceSpacing);
            }

            // Truyền giới hạn tốc độ từ lát phía trước về các lát phía sau, không phụ thuộc ID.
            for (int pass = 0; pass < count; pass++)
            {
                bool changed = false;
                for (int i = 0; i < sliceCount; i++)
                {
                    int leader = _leaders[i];
                    if (leader < 0) continue;
                    float allowed = _leaderGap[i] + _pathTravel[leader];
                    if (allowed >= _pathTravel[i]) continue;
                    _pathTravel[i] = allowed;
                    changed = true;
                }
                if (!changed) break;
            }
        }
    }
}
