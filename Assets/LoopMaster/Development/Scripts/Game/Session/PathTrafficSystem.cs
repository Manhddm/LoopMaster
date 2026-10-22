using System;
using System.Collections.Generic;
using LoopMaster.Core.Actor.Path;

namespace LoopMaster.Development.Scripts.Game.Session
{
    /// <summary>
    /// Điều phối lưu lượng giao thông của các lát cắt trên đường ray:
    /// - Quản lý leader-follower (lát phía trước và khoảng cách nối đuôi an toàn)
    /// - Ngắt link khép vòng của ray để các nhóm cùng màu không đuổi nhau vô tận
    /// - Giới hạn tốc độ trước cổng xả của khay đang phát lát (Emission Gate)
    /// - Lan truyền sóng giới hạn tốc độ từ lát đi trước tới các lát theo sau
    /// </summary>
    public sealed class PathTrafficSystem
    {
        public const float SliceSpacing = 0.11f;
        public const float DistanceTolerance = 0.00001f;
        public const float SameColorCatchUpMultiplier = 1.5f;

        private float[] _pathTravel = Array.Empty<float>();
        private float[] _leaderGap = Array.Empty<float>();
        private int[] _leaders = Array.Empty<int>();
        private bool[] _boosting = Array.Empty<bool>();
        private bool[] _releaseLocked = Array.Empty<bool>();

        public ReadOnlySpan<float> AllowedTravel => _pathTravel;

        public float GetSliceAllowedTravel(int sliceIndex) => _pathTravel[sliceIndex];
        public int GetSliceLeader(int sliceIndex) => _leaders[sliceIndex];
        public float GetSliceLeaderGap(int sliceIndex) => _leaderGap[sliceIndex];

        public void Initialize(int sliceCapacity)
        {
            _pathTravel = new float[sliceCapacity];
            _leaderGap = new float[sliceCapacity];
            _leaders = new int[sliceCapacity];
            _boosting = new bool[sliceCapacity];
            _releaseLocked = new bool[sliceCapacity];
        }

        public void Reset()
        {
            _pathTravel = Array.Empty<float>();
            _leaderGap = Array.Empty<float>();
            _leaders = Array.Empty<int>();
            _boosting = Array.Empty<bool>();
            _releaseLocked = Array.Empty<bool>();
        }

        public float LimitSliceTravelAtEmissionGate(Slice slice, float travel, RoadLedger road)
        {
            // Lát thuộc đợt đang nhả: đứng yên đến khi khay nhả hết.
            if (slice.IsHeldOnPath) return 0;
            var path = slice.Path;
            var lane = road.GetLane(path);
            if (lane == null || lane.EmittingBox == null) return travel;
            var source = lane.EmittingBox;
            // Các lát thuộc chính đợt đang xuất phát của khay này không bị cổng chặn của khay giữ lại.
            if (slice.Source == source && slice.BatchOrder == source.EmissionOrder &&
                slice.Travelled <= Slice.LandingSpots * SliceSpacing) return travel;
            float toPort = path.Wrap(source.PortDistance - slice.Distance);
            if (toPort <= DistanceTolerance || slice.GatePassOrder == source.EmissionOrder) return travel;
            return Math.Min(travel, Math.Max(0, toPort - SliceSpacing * 3));
        }

        public void CalculateAllowedSliceTravel(IReadOnlyList<Slice> slices, RoadLedger road, float baseTravel)
        {
            int sliceCount = slices.Count;
            if (_pathTravel.Length < sliceCount)
            {
                Initialize(sliceCount);
            }

            int count = 0;
            for (int i = 0; i < sliceCount; i++)
            {
                var slice = slices[i];
                _leaders[i] = -1;
                _leaderGap[i] = 0;
                _boosting[i] = false;
                if (slice.Location != SliceLocation.OnPath)
                {
                    _pathTravel[i] = 0;
                    continue;
                }
                count++;
                var path = slice.Path;
                float gap = path.Length;
                for (int j = 0; j < sliceCount; j++)
                {
                    var leader = slices[j];
                    if (j == i || leader.Location != SliceLocation.OnPath || leader.Path != slice.Path) continue;
                    // Lát cùng đợt có thứ tự nhả sau không bao giờ chặn lát nhả trước (kể cả khi đang chờ ở điểm đáp phía trước).
                    if (leader.Source == slice.Source && leader.BatchOrder == slice.BatchOrder && leader.BatchIndex > slice.BatchIndex) continue;
                    float candidate = path.Wrap(leader.Distance - slice.Distance);
                    // Lát cùng đợt đáp chồng nhau: chỉ lát có BatchIndex nhỏ hơn mới là leader, tránh chặn lẫn nhau.
                    if (candidate <= DistanceTolerance &&
                        !(leader.Source == slice.Source && leader.BatchOrder == slice.BatchOrder && leader.BatchIndex < slice.BatchIndex)) continue;
                    if (candidate > gap + DistanceTolerance) continue;
                    if (Math.Abs(candidate - gap) <= DistanceTolerance && _leaders[i] >= 0)
                    {
                        var currentLeader = slices[_leaders[i]];
                        // Khi nhiều lát cùng đợt đang chồng tại 1 điểm đáp, lát có BatchIndex lớn hơn (xuất phát muộn hơn)
                        // mới là lát nằm ngay phía trước lát đi sau.
                        if (leader.Source != currentLeader.Source ||
                            leader.BatchOrder != currentLeader.BatchOrder ||
                            leader.BatchIndex < currentLeader.BatchIndex)
                            continue;
                    }
                    gap = candidate;
                    _leaders[i] = j;
                }
                if (_leaders[i] >= 0)
                {
                    _leaderGap[i] = Math.Max(0, gap - SliceSpacing);
                }
            }

            // Ray luôn wrap nên khi mọi lát đều có leader, đồ thị leader là một vòng khép kín:
            // lát đầu đoàn nhận lát cuối đoàn làm leader. Hai nhóm cùng màu khi đó cùng boost 1.5x,
            // khoảng cách không đổi và chúng đuổi nhau vòng quanh ray mãi. Ngắt đúng một link để đồ thị
            // thành chuỗi tuyến tính (mỗi lát tối đa 1 leader, không còn chu trình) trước khi tính boost.
            BreakClosingLink(slices, road);

            // Đợt đang nhả: khoảng cách giữa các lát trong đợt được tạo bởi ReleaseWait, và công thức đó
            // chỉ đúng khi CẢ ĐOÀN chạy đúng tốc độ gốc. Nếu lát đầu vừa rời khỏi miệng khay đã boost 1.5x
            // trong khi các lát sau còn đang đếm ReleaseWait (chạy 1.0x hoặc đứng yên), khoảng cách ngay
            // tại miệng khay bị kéo giãn và cả đợt không bao giờ xếp đều được nữa.
            // Vì vậy khóa boost cho toàn bộ đợt cho tới khi lát cuối cùng nhả xong (hết ReleaseWait và
            // không còn IsHeldOnPath); sau đó cụm mới được đuổi như một khối cứng.
            for (int i = 0; i < sliceCount; i++)
            {
                _releaseLocked[i] = false;
                var releasing = slices[i];
                if (releasing.Location != SliceLocation.OnPath || releasing.Source == null) continue;
                if (!releasing.IsHeldOnPath && releasing.ReleaseWait <= DistanceTolerance) continue;
                for (int j = 0; j < sliceCount; j++)
                {
                    var other = slices[j];
                    if (other.Location != SliceLocation.OnPath) continue;
                    if (other.Source != releasing.Source || other.BatchOrder != releasing.BatchOrder) continue;
                    _releaseLocked[j] = true;
                }
            }

            // Xác định lát nào được boost. Boost lan ngược về phía sau qua các lát đã nối đuôi
            // (cùng màu, gap <= SliceSpacing) để cả cụm tăng tốc như một khối cứng: nếu chỉ lát
            // có gap lớn mới boost thì mỗi tick mới có thêm một lát phía sau nhận ra, khoảng cách
            // trong cụm sẽ giãn dần (0.11 -> 0.135 -> ...) rồi co lại, nhìn như cụm giật/không đều.
            // - Lát có leader trực tiếp cùng màu và chưa nối đuôi: boost để đuổi theo.
            // - Lát đã nối đuôi một lát đang boost: boost theo để giữ nguyên khoảng cách trong cụm.
            // - Lát thuộc đợt đang nhả: luôn 1.0x để giữ đúng khoảng cách do ReleaseWait tạo ra.
            // - Còn lại (không leader, leader khác màu, hoặc leader chạy tốc độ gốc): 1.0x.
            for (int pass = 0; pass < count; pass++)
            {
                bool changed = false;
                for (int i = 0; i < sliceCount; i++)
                {
                    if (_boosting[i] || _releaseLocked[i] || slices[i].Location != SliceLocation.OnPath) continue;
                    int leader = _leaders[i];
                    if (leader < 0 || slices[leader].ColorId != slices[i].ColorId) continue;
                    if (_leaderGap[i] > DistanceTolerance || _boosting[leader])
                    {
                        _boosting[i] = true;
                        changed = true;
                    }
                }
                if (!changed) break;
            }

            for (int i = 0; i < sliceCount; i++)
            {
                var slice = slices[i];
                if (slice.Location != SliceLocation.OnPath) continue;

                float desiredTravel = _boosting[i]
                    ? baseTravel * SameColorCatchUpMultiplier
                    : baseTravel;

                _pathTravel[i] = LimitSliceTravelAtEmissionGate(slice, desiredTravel, road);
                if (slice.IsHeldOnPath)
                {
                    // Đang chờ cả đợt nhả xong; lát nhả sau chờ lâu hơn để tách nhau đúng SliceSpacing khi xuất phát.
                    slice.ReleaseWait = Slice.CalculateReleaseWait(slice.BatchIndex);
                    _pathTravel[i] = 0;
                }
                else if (slice.ReleaseWait > 0)
                {
                    slice.ReleaseWait -= baseTravel;
                    float leftover = slice.ReleaseWait > 0 ? 0 : Math.Min(_pathTravel[i], -slice.ReleaseWait);
                    if (slice.ReleaseWait <= 0) slice.ReleaseWait = 0;
                    _pathTravel[i] = leftover;
                }
            }

            // Truyền giới hạn tốc độ từ lát phía trước về các lát phía sau, không phụ thuộc ID.
            // Bước này chạy SAU khi áp dụng boost và dùng _pathTravel[leader] đã boost,
            // để lát sau không bao giờ vượt quá _leaderGap[i] + _pathTravel[leader].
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

        /// <summary>
        /// Ngắt link "khép vòng" của ray: bỏ leader của đúng một lát để vòng leader thành chuỗi tuyến tính.
        /// - Chỉ ngắt khi vòng thực sự kín (mọi lát trên ray đều có leader). Nếu đã có lát không leader
        ///   (ví dụ lát đầu đợt bị loại trừ cùng batch) thì vòng đã hở, không được cắt thêm link nội bộ.
        /// - Chọn lát có khoảng trống phía trước lớn nhất, tức khoảng trống tự nhiên giữa nhóm đi đầu và
        ///   nhóm đi cuối; ngắt ở đó ít ảnh hưởng tới việc dồn hàng nhất.
        /// - Hòa khoảng trống: chọn phía mà nhóm được đuổi (nhóm chứa leader của lát bị ngắt) ít lát hơn,
        ///   để nhóm ít số lượng là bên đuổi theo nhóm nhiều hơn.
        /// </summary>
        private void BreakClosingLink(IReadOnlyList<Slice> slices, RoadLedger road)
        {
            for (int p = 0; p < road.LaneCount; p++)
            {
                var path = road.GetLane(p).Path;
                // Vòng leader chỉ khép kín khi mọi lát trên ray đều có leader.
                bool closed = true;
                for (int i = 0; i < slices.Count; i++)
                {
                    if (slices[i].Location == SliceLocation.OnPath && slices[i].Path == path && _leaders[i] < 0)
                    {
                        closed = false;
                        break;
                    }
                }
                if (!closed) continue;

                int best = -1;
                float bestGap = -1f;
                for (int i = 0; i < slices.Count; i++)
                {
                    if (slices[i].Location != SliceLocation.OnPath || slices[i].Path != path) continue;
                    float gap = _leaderGap[i];
                    if (best < 0 || gap > bestGap + DistanceTolerance)
                    {
                        best = i;
                        bestGap = gap;
                        continue;
                    }
                    if (Math.Abs(gap - bestGap) <= DistanceTolerance &&
                        CountBatchSlices(slices, slices[_leaders[i]]) < CountBatchSlices(slices, slices[_leaders[best]]))
                    {
                        best = i;
                        bestGap = gap;
                    }
                }
                if (best < 0) continue;
                _leaders[best] = -1;
                _leaderGap[best] = 0;
            }
        }

        /// <summary>Số lát đang chạy trên ray thuộc cùng đợt nhả (cùng khay nguồn và cùng thứ tự đợt).</summary>
        private static int CountBatchSlices(IReadOnlyList<Slice> slices, Slice reference)
        {
            int count = 0;
            for (int i = 0; i < slices.Count; i++)
            {
                var slice = slices[i];
                if (slice.Location != SliceLocation.OnPath) continue;
                if (slice.Path != reference.Path) continue;
                if (slice.Source != reference.Source || slice.BatchOrder != reference.BatchOrder) continue;
                count++;
            }
            return count;
        }
    }
}
