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
                box.TopCube?.PlayReceiveFeedback();
                undo.HandleSliceCommitted(slice, box);
                slice.Deactivate();
                onBoxCommitted?.Invoke(box);
            }
        }

        public void MoveSlicesAlongPathOrBeginReceiving(
            PathTrafficSystem traffic,
            RoadLedger road,
            IReadOnlyList<Box> boxes)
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
                }
                else
                {
                    var lane = road.GetLane(path);
                    if (slice.GatePassOrder != 0 && lane?.EmittingBox != null &&
                        path.Wrap(lane.EmittingBox.PortDistance - slice.Distance) <= travel)
                        slice.GatePassOrder = 0;
                    slice.Distance = path.Wrap(slice.Distance + travel);
                    slice.Travelled += travel;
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
                // Đáp tại miệng khay; lát chỉ bắt đầu chạy trên ray ở bước mô phỏng sau.
                slice.Travelled = 0;
                slice.Distance = path.Wrap(source.PortDistance);
                slice.PlayLandingBounce();
            }
        }

        public void SelectEmittingBoxForEachPath(RoadLedger road, IReadOnlyList<Box> boxes)
        {
            // Mỗi ray chỉ có một khay được phát lát tại một thời điểm; chọn theo thứ tự nhấn.
            for (int p = 0; p < road.LaneCount; p++)
            {
                var lane = road.GetLane(p);
                var path = lane.Path;
                if (lane.EmittingBox != null && !lane.EmittingBox.IsEmitting)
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
            PuzzleUndoService undo)
        {
            // Chỉ phát lát tiếp theo khi hết cooldown và còn khoảng trống ở miệng ray.
            for (int p = 0; p < road.LaneCount; p++)
            {
                var lane = road.GetLane(p);
                if (lane.EmittingBox == null) continue;
                var source = lane.EmittingBox;
                source.EmissionCooldown = Math.Max(0, source.EmissionCooldown - deltaTime);
                if (source.PendingEmission == 0 || source.EmissionCooldown > PathTrafficSystem.DistanceTolerance ||
                    !HasSpaceToEmitNextSlice(source, pathSpeed, emissionDuration, road, traffic)) continue;
                StartEmittingNextSlice(source, pathSpeed, sliceFactory, undo);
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
            for (int i = 0; i < _slices.Length; i++)
            {
                var slice = _slices[i];
                if (slice.Path != source.Path) continue;
                float position;
                if (slice.Location == SliceLocation.OnPath)
                    position = slice.Distance + traffic.LimitSliceTravelAtEmissionGate(slice, pathSpeed * emissionDuration, road);
                else if (slice.Location == SliceLocation.Emitting)
                    position = slice.Distance + pathSpeed * slice.EmissionTime;
                else continue;
                // Dự đoán khoảng cách tại điểm đáp, kể cả lát còn đang bay từ khay lên ray.
                float gap = path.Wrap(position - source.PortDistance);
                if (Math.Min(gap, path.Length - gap) + PathTrafficSystem.DistanceTolerance < PathTrafficSystem.SliceSpacing) return false;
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
                float gap = path.Wrap(slice.Distance - landing.Distance);
                if (Math.Min(gap, path.Length - gap) + PathTrafficSystem.DistanceTolerance < PathTrafficSystem.SliceSpacing) return false;
            }
            return true;
        }

        private void StartEmittingNextSlice(
            Box source,
            float pathSpeed,
            ISliceFactory sliceFactory,
            PuzzleUndoService undo)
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
            source.EmissionCooldown = PathTrafficSystem.SliceSpacing / pathSpeed;
            var emptiedCube = source.PopSlice();
            if (emptiedCube != null) emptiedCube.ReturnToPool();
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
