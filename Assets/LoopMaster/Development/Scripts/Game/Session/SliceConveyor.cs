using System;
using System.Collections.Generic;
using LoopMaster.Core.Actor.Path;
using LoopMaster.Development.Scripts.Game.Boxs;
using LoopMaster.Development.Scripts.Game.Factory.Cube;
using LoopMaster.Development.Scripts.Game.Factory.Slice;
using LoopMaster.Development.Scripts.Game.Map;

namespace LoopMaster.Development.Scripts.Game.Session
{
    /// <summary>
    /// Điều phối vòng đời và các pha di chuyển của các lát cắt (Slice) trên hệ thống băng tải đường ray:
    /// - Quản lý mảng buffer các đối tượng Slice được tái sử dụng trong suốt màn chơi
    /// - Phát lát từ khay nguồn lên ray (Emission)
    /// - Di chuyển lát theo phân luồng giao thông (Movement)
    /// - Hút lát vào khay nhận thỏa mãn điều kiện màu (Reception)
    /// </summary>
    public sealed class SliceConveyor
    {
        private Slice[] _slices = Array.Empty<Slice>();

        public Slice[] Slices => _slices;
        public int SliceCount => _slices.Length;

        public void Initialize(int totalSlices, ISliceFactory sliceFactory, MapBuilder layout)
        {
            _slices = new Slice[totalSlices];
            for (int i = 0; i < totalSlices; i++)
            {
                var slice = sliceFactory.Create(1);
                _slices[i] = slice;
                if (layout != null) slice.CachedTransform.SetParent(layout.GeneratedRoot, false);
                slice.Deactivate();
            }
        }

        public void Clear()
        {
            for (int i = 0; i < _slices.Length; i++)
            {
                if (_slices[i] != null)
                    _slices[i].ReturnToPool();
            }
            _slices = Array.Empty<Slice>();
        }

        public void CommitFinishedReceivingSlices(
            float deltaTime,
            float receiveDuration,
            ICubeFactory cubeFactory,
            MapBuilder layout,
            PuzzleUndoService undo,
            Action<Box> onBoxCommitted)
        {
            // Chốt lát đã nhận xong trước khi tìm nơi nhận mới; khay có thể vừa mở thêm chỗ.
            for (int i = 0; i < _slices.Length; i++)
            {
                var slice = _slices[i];
                if (slice.Location != SliceLocation.Receiving) continue;
                slice.ReceiveTime += deltaTime;
                if (slice.ReceiveTime < receiveDuration) continue;
                var box = slice.Target;
                if (box.TopCube == null || box.TopCube.SliceCount == Slice.PerCube)
                    box.AddReceivingCube(cubeFactory.Create(slice.Type, layout));
                box.CommitSlice();
                if (box.TopCube != null) box.TopCube.PlayReceiveFeedback();
                undo.HandleSliceCommitted(slice, box);
                slice.Deactivate();
                onBoxCommitted?.Invoke(box);
            }
        }

        public void MoveSlicesAlongPathOrBeginReceiving(
            PathTrafficSystem traffic,
            RoadLedger road,
            IReadOnlyList<Box> boxes,
            Action<int> onSliceReceiving = null)
        {
            // Lát gặp khay nhận cùng màu thì rời ray; nếu không, tiến theo khoảng đã tính.
            for (int i = 0; i < _slices.Length; i++)
            {
                var slice = _slices[i];
                if (slice.Location != SliceLocation.OnPath) continue;
                var path = slice.Path;
                float travel = traffic.GetSliceAllowedTravel(i);
                var receiver = FindNearestBoxThatCanReceiveColor(boxes, slice.Path, slice.Distance, slice.ColorId, travel);
                if (receiver != null)
                {
                    road.ReleaseOccupied(slice.Path);
                    slice.BeginReceive(receiver);
                    onSliceReceiving?.Invoke(Math.Max(0, receiver.ReceiveComboCount - 1));
                }
                else
                {
                    var lane = road.GetLane(path);
                    var emittingBoxBefore = lane != null ? lane.EmittingBox : null;
                    float toPortBefore = emittingBoxBefore != null ? path.Wrap(emittingBoxBefore.PortDistance - slice.Distance) : 0;
                    slice.Distance = path.Wrap(slice.Distance + travel);
                    slice.Travelled += travel;
                    if (slice.GatePassOrder != 0 && lane != null)
                    {
                        var emittingBoxAfter = lane.EmittingBox;
                        if (emittingBoxAfter != null)
                        {
                            float toPortAfter = path.Wrap(emittingBoxAfter.PortDistance - slice.Distance);
                            if (toPortBefore <= travel + PathTrafficSystem.DistanceTolerance && toPortAfter > toPortBefore)
                                slice.GatePassOrder = 0;
                        }
                    }
                }
            }
        }

        public void FinishSlicesEnteringPath(float deltaTime, float emissionDuration, RoadLedger road)
        {
            // Chuyển lát đã bay xong từ phần giữ chỗ (Reserved) sang phần đang chiếm ray (Occupied).
            for (int i = 0; i < _slices.Length; i++)
            {
                var slice = _slices[i];
                if (slice.Location != SliceLocation.Emitting) continue;
                slice.EmissionTime += deltaTime;
                if (slice.EmissionTime < emissionDuration) continue;
                // Kiểm tra lại chỗ đáp thực tế vì các lát trên ray có thể đã dừng.
                if (!HasSpaceForLandingSlice(slice)) { slice.EmissionTime = emissionDuration; continue; }
                var path = slice.Path;
                var source = slice.Source;
                road.PromoteReservedToOccupied(path);
                source.EmittingSlices--;
                slice.Location = SliceLocation.OnPath;
                // Chốt scale về đúng chuẩn của ray ngay khi đáp: frame chuyển trạng thái không còn đi qua pha nhảy
                // nên nếu không ép ở đây, scale sẽ dừng ở giá trị lơ lửng của frame cuối.
                slice.SnapToRoadScale();
                // Đáp tại miệng khay; lát chỉ bắt đầu chạy trên ray ở bước mô phỏng sau.
                slice.Travelled = 0;
            }
        }

        /// <summary>
        /// Kiểm tra xem đợt phát của khay còn lát nào đang đứng chờ xuất phát (ReleaseWait > 0) tại các điểm đáp hay không.
        /// Giữ cổng chặn (Emission Gate) đóng cho tới khi toàn bộ lát của đợt đã bắt đầu lăn bánh.
        /// </summary>
        public bool HasUnreleasedBatchSlices(Box source)
        {
            for (int i = 0; i < _slices.Length; i++)
            {
                var slice = _slices[i];
                if (slice.Location == SliceLocation.OnPath &&
                    slice.Source == source &&
                    slice.BatchOrder == source.EmissionOrder &&
                    slice.ReleaseWait > PathTrafficSystem.DistanceTolerance)
                    return true;
            }
            return false;
        }

        public void SelectEmittingBoxForEachPath(RoadLedger road, IReadOnlyList<Box> boxes)
        {
            // Mỗi ray chỉ có một khay được phát lát tại một thời điểm; chọn theo thứ tự nhấn.
            // Giữ EmittingBox cho đến khi toàn bộ lát của đợt đã đáp xong VÀ đã tách khỏi điểm chờ (ReleaseWait == 0).
            for (int p = 0; p < road.LaneCount; p++)
            {
                var lane = road.GetLane(p);
                var path = lane.Path;
                if (lane.EmittingBox != null && !lane.EmittingBox.IsEmitting && !HasUnreleasedBatchSlices(lane.EmittingBox))
                    lane.EmittingBox = null;
                if (lane.EmittingBox == null)
                {
                    long order = long.MaxValue;
                    for (int b = 0; b < boxes.Count; b++)
                    {
                        var box = boxes[b];
                        if (box.Path != path || box.PendingEmission == 0 || box.EmissionOrder >= order) continue;
                        lane.EmittingBox = box;
                        order = box.EmissionOrder;
                    }
                    if (lane.EmittingBox != null)
                    {
                        var source = lane.EmittingBox;
                        for (int i = 0; i < _slices.Length; i++)
                        {
                            var slice = _slices[i];
                            if (slice.Location != SliceLocation.OnPath || slice.Path != path) continue;
                            float toPort = path.Wrap(source.PortDistance - slice.Distance);
                            if (toPort < PathTrafficSystem.SliceSpacing) slice.GatePassOrder = source.EmissionOrder;
                        }
                    }
                }
            }
        }

        public void StartNextSliceEmissionOnEachPath(
            float deltaTime,
            float pathSpeed,
            float emissionDuration,
            RoadLedger road,
            PathTrafficSystem traffic,
            ISliceFactory sliceFactory,
            PuzzleUndoService undo,
            Action onSliceEmitted = null,
            bool isSpeedUp = false)
        {
            // Chỉ phát lát tiếp theo khi hết cooldown và còn khoảng trống ở miệng ray.
            for (int p = 0; p < road.LaneCount; p++)
            {
                var lane = road.GetLane(p);
                if (lane.EmittingBox == null) continue;
                var source = lane.EmittingBox;
                source.EmissionCooldown = Math.Max(0, source.EmissionCooldown - deltaTime);
                source.PostReleaseCooldown = Math.Max(0, source.PostReleaseCooldown - deltaTime);
                if (source.PendingEmission == 0 || source.EmissionCooldown > PathTrafficSystem.DistanceTolerance ||
                    !HasSpaceToEmitNextSlice(source, pathSpeed, emissionDuration, road, traffic)) continue;
                StartEmittingNextSlice(source, sliceFactory, undo, onSliceEmitted, isSpeedUp);
            }
        }

        public bool HasSpaceToEmitNextSlice(
            Box source,
            float pathSpeed,
            float emissionDuration,
            RoadLedger road,
            PathTrafficSystem traffic)
        {
            var path = source.Path;
            // Lát đầu tiên của đợt phải chắc chắn cả 3 điểm đáp đều trống; các lát sau chỉ cần điểm đáp của chính nó.
            int spotsToCheck = source.EmittedInBatch == 0 ? Slice.LandingSpots : 1;
            for (int s = 0; s < spotsToCheck; s++)
            {
                float offset = source.EmittedInBatch == 0
                    ? Slice.LandingSpotOffset(s)
                    : Slice.LandingOffset(source.EmittedInBatch);
                float landing = path.Wrap(source.PortDistance + offset);
                for (int i = 0; i < _slices.Length; i++)
                {
                    var slice = _slices[i];
                    if (slice.Path != source.Path) continue;
                    // Các lát cùng đợt đáp chồng lên nhau nên không tính khoảng cách với nhau.
                    if (slice.IsInBatchOf(source)) continue;
                    float position;
                    if (slice.Location == SliceLocation.OnPath)
                    {
                        // Không nhả khi đang có lát cũ nằm ngay trong vùng điểm đáp hiện tại.
                        float currentGap = path.Wrap(slice.Distance - landing);
                        if (Math.Min(currentGap, path.Length - currentGap) + PathTrafficSystem.DistanceTolerance < PathTrafficSystem.SliceSpacing)
                            return false;
                        position = slice.Distance + traffic.LimitSliceTravelAtEmissionGate(slice, pathSpeed * emissionDuration, road);
                    }
                    else if (slice.Location == SliceLocation.Emitting)
                        position = slice.Distance + pathSpeed * slice.EmissionTime;
                    else continue;
                    // Dự đoán khoảng cách tại điểm đáp, kể cả lát còn đang bay từ khay lên ray.
                    float gap = path.Wrap(position - landing);
                    if (Math.Min(gap, path.Length - gap) + PathTrafficSystem.DistanceTolerance < PathTrafficSystem.SliceSpacing) return false;
                }
            }
            return true;
        }

        public bool HasSpaceForLandingSlice(Slice landing)
        {
            var path = landing.Path;
            for (int i = 0; i < _slices.Length; i++)
            {
                var slice = _slices[i];
                if (slice.Location != SliceLocation.OnPath || slice.Path != landing.Path) continue;
                // Lát cùng đợt đang chờ ở miệng khay: được phép đáp chồng.
                if (slice.IsHeldOnPath && slice.Source == landing.Source && slice.BatchOrder == landing.BatchOrder) continue;
                float gap = path.Wrap(slice.Distance - landing.Distance);
                if (Math.Min(gap, path.Length - gap) + PathTrafficSystem.DistanceTolerance < PathTrafficSystem.SliceSpacing) return false;
            }
            return true;
        }

        private void StartEmittingNextSlice(
            Box source,
            ISliceFactory sliceFactory,
            PuzzleUndoService undo,
            Action onSliceEmitted,
            bool isSpeedUp)
        {
            // Lấy một lát rảnh từ pool; khối nguồn chỉ rời khay khi đã phát hết 10 lát.
            int free = 0;
            while (free < _slices.Length && _slices[free].Location != SliceLocation.Inactive) free++;
            if (free == _slices.Length) throw new InvalidOperationException("Slice buffer exhausted.");
            var cube = source.TopCube;
            int slot = cube.SlotIndex * Slice.PerCube + cube.SliceCount - 1;
            var slice = _slices[free];
            sliceFactory.Configure(slice, cube.Type);
            slice.BeginEmission(cube.Type, source, slot);
            undo.TrackActiveSlice(slice, source);
            source.EmissionCooldown = isSpeedUp
                ? PuzzleSession.SpeedUpSliceInterval
                : PuzzleSession.NormalSliceInterval;
            var emptiedCube = source.PopSlice();
            // Lát cuối cùng rời khỏi hộp: đặt độ trễ ổn định postReleaseDelay (300ms).
            if (source.PendingEmission == 0)
                source.PostReleaseCooldown = PuzzleSession.PostReleaseDelay;
            if (emptiedCube != null) emptiedCube.ReturnToPool();
            onSliceEmitted?.Invoke();
        }

        public static Box FindNearestBoxThatCanReceiveColor(
            IReadOnlyList<Box> boxes,
            PathRuntime path,
            float from,
            int color,
            float maxTravel)
        {
            // Tìm khay hợp màu gần nhất theo chiều chạy, kể cả khay đã phát lát.
            // Khay ngay tại vị trí hiện tại chỉ được gặp lại sau một vòng, không hút lát vừa đáp.
            Box best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < boxes.Count; i++)
            {
                var box = boxes[i];
                if (box.Path != path || !box.CanReceiveColor(color)) continue;
                float distance = path.Wrap(box.PortDistance - from);
                if (distance <= PathTrafficSystem.DistanceTolerance) distance = path.Length;
                if (distance > maxTravel || distance >= bestDistance) continue;
                best = box;
                bestDistance = distance;
            }
            return best;
        }
    }
}
