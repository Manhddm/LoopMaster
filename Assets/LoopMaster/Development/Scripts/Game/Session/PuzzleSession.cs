using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LitMotion;
using LoopMaster.Core.Actor.Box;
using LoopMaster.Core.Actor.Path;
using LoopMaster.Core.Data;
using LoopMaster.Development.Scripts.Game;
using LoopMaster.Development.Scripts.Game.Boxs;
using LoopMaster.Development.Scripts.Game.Command;
using LoopMaster.Development.Scripts.Game.Cubes;
using LoopMaster.Development.Scripts.Game.Factory.Cube;
using LoopMaster.Development.Scripts.Game.Factory.Slice;
using LoopMaster.Development.Scripts.Game.Map;
using R3;
using UnityEngine;
using VContainer;
using VitalRouter;

namespace LoopMaster.Development.Scripts.Game.Session
{
    public enum PuzzleState { Playing, Won, Failed }
    public enum MoveResult { Accepted, NotPlaying, InvalidBox, Blocked, HiddenOrFixed, PathFull }

    /// <summary>Điều phối việc chuyển lát giữa các khay và chuyển động trên ray; cấp phát bộ đệm khi tải màn.</summary>
    public sealed class PuzzleSession
    {
        #region Dữ liệu và trạng thái

        public const float PathSpeed = 3f;
        public const float ReceiveDuration = 0.25f;
        public const float SliceSpacing = .15f;
        public const float EmissionDuration = .25f;
        private const float SimulationStep = SliceSpacing / PathSpeed * .5f;
        private const float DistanceTolerance = .00001f;
        private long _emissionOrder;
        private Slice[] _slices = Array.Empty<Slice>();
        private Box[] _boxes = Array.Empty<Box>();
        private PathRuntime[] _paths = Array.Empty<PathRuntime>();
        private readonly RoadLedger _road = new();
        public RoadLedger Road => _road;

        public PathLane GetLane(PathRuntime path) => _road.GetLane(path);
        public PathLane GetLane(int index) => _road.GetLane(index);
        public ReadOnlySpan<PathLane> Lanes => _road.Lanes;
        private float[] _pathTravel = Array.Empty<float>();
        private float[] _leaderGap = Array.Empty<float>();
        private int[] _leaders = Array.Empty<int>();
        [Inject] private readonly ICommandPublisher _publisher;
        private readonly ICubeFactory _cubeFactory;
        private readonly ISliceFactory _sliceFactory;
        private MapBuilder _layout;
        private bool _checkingCompletion;
        private readonly PuzzleUndoService _undo = new();
        public PuzzleUndoService Undo => _undo;

        public const float UndoRescueDuration = PuzzleUndoService.UndoRescueDuration;
        public ReactiveProperty<bool> IsWaitingUndoRescue => _undo.IsWaitingUndoRescue;
        public ReactiveProperty<bool> CanUseUndo => _undo.CanUseUndo;

        public PuzzleSession(ICubeFactory cubeFactory, ISliceFactory sliceFactory, ICommandPublisher publisher = null)
        {
            _cubeFactory = cubeFactory;
            _sliceFactory = sliceFactory;
            _publisher = publisher;
        }
        public ReadOnlySpan<Slice> Slices => _slices;
        public ReadOnlySpan<Box> Boxes => _boxes;
        public ReadOnlySpan<PathRuntime> Paths => _paths;
        private readonly ReactiveProperty<PuzzleState> _state = new(PuzzleState.Playing);
        public ReadOnlyReactiveProperty<PuzzleState> State => _state;
        private bool _isBound;
        // Sức chứa chung của toàn level; đọc các bộ đếm O(1), không cấp phát.
        public int RoadCapacity => _road.RoadCapacity;
        public int Generation { get; private set; }

        // Capacity is measured in slices; the HUD displays whole cube slots.
        public bool TryAddExtraSlots(int expectedGeneration)
        {
            if (Generation != expectedGeneration || State.CurrentValue != PuzzleState.Playing)
                return false;
            _road.AddCapacity(2 * Slice.PerCube);
            _undo.CancelRescue();
            return true;
        }

        public bool HasAnySwapableBox()
        {
            if (State.CurrentValue != PuzzleState.Playing) return false;
            for (int i = 0; i < _boxes.Length; i++)
            {
                if (_boxes[i] != null && _boxes[i].CanSwap)
                    return true;
            }
            return false;
        }

        public bool HasAnyShuffleableBox() => HasAnySwapableBox();

        public bool TrySwapBox(Box box, int expectedGeneration)
        {
            if (Generation != expectedGeneration || State.CurrentValue != PuzzleState.Playing)
                return false;
            if (box == null || (uint)box.Id >= (uint)_boxes.Length || _boxes[box.Id] != box)
                return false;
            if (!box.TrySwapCubes())
                return false;

            _undo.InvalidateRecord();
            CompleteBoxesThatAreReady(box);
            EvaluateWinOrLoss();
            ValidateInvariantsInDevelopmentBuild();
            return true;
        }

        public bool TryShuffleBox(Box box, int expectedGeneration) => TrySwapBox(box, expectedGeneration);

        public ReactiveProperty<int> RoadOccupied => _road.RoadOccupied;
        public int RoadReserved => _road.RoadReserved;
        public int RoadAvailable => _road.RoadAvailable;
        // Các bộ đếm trên ray và tiến độ màn đều tính theo lát, không tính theo khối.
        public int TotalUnits { get; private set; }
        public int CompletedUnits { get; private set; }
        public int CompletedBoxes { get; private set; }
        public bool HasUnsupportedRules { get; private set; }




        #endregion

        #region Khởi tạo màn và lệnh từ bên ngoài

        public void Initialize(LevelGameData level, PathRuntime[] paths, BoxRoute[] routes, IReadOnlyList<Box> boxes, MapBuilder layout = null)
        {
            // Kiểm tra dữ liệu trước khi nhận quyền sở hữu các khay và tạo lát dùng cho màn này.
            if (level?.Boxes == null || level.Boxes.Count == 0 || paths == null || paths.Length == 0 ||
                routes == null || routes.Length != level.Boxes.Count || boxes == null || boxes.Count != level.Boxes.Count)
                throw new ArgumentException("Session requires boxes, paths and a route for every box.");
            if (level.PathLength < 1)
                throw new ArgumentException("Level PathLength must be positive.", nameof(level));
            int roadCapacity = checked(level.PathLength * Slice.PerCube);
            for (int p = 0; p < paths.Length; p++)
                if (paths[p] == null) throw new ArgumentException("Session contains a null path.");
            bool groupBlocked = (level.Groups != null && level.Groups.Count > 0) ||
                (level.Covers != null && level.Covers.Count > 0) ||
                (level.SurpriseDatas != null && level.SurpriseDatas.Count > 0);
            int totalCubes = 0, totalSlots = 0;
            for (int i = 0; i < level.Boxes.Count; i++)
            {
                var data = level.Boxes[i];
                if (data == null || (uint)data.BoxType > (uint)BoxType.Long || routes[i].PathId < 0 ||
                    routes[i].PathId >= paths.Length || float.IsNaN(routes[i].Distance) || float.IsInfinity(routes[i].Distance))
                    throw new ArgumentException("Invalid box route or data.");
                int count = data.Cubes?.Count ?? 0;
                if (boxes[i] == null || boxes[i].Count != count)
                    throw new ArgumentException("Built box does not match its level data.");
                if (count > GetBoxCapacityInCubes(data.BoxType)) throw new ArgumentException($"Box {i} exceeds its capacity.");
                for (int j = 0; j < count; j++)
                {
                    var cube = data.Cubes[j];
                    if (cube == null || cube.Type <= 0 || cube.Type == 100 || cube.Type == 200 || cube.Type >= 300)
                        throw new ArgumentException("Invalid cube type.");
                }
                totalCubes = checked(totalCubes + count);
                totalSlots = checked(totalSlots + GetBoxCapacityInCubes(data.BoxType));
            }
            int totalSlices = checked(totalCubes * Slice.PerCube);
            if (_isBound) throw new InvalidOperationException("Clear the previous session before binding a new map.");
            _isBound = true;
            _layout = layout;
            _slices = new Slice[totalSlices];
            _pathTravel = new float[totalSlices];
            _leaderGap = new float[totalSlices];
            _leaders = new int[totalSlices];
            _boxes = new Box[boxes.Count];
            // Nhận quyền sở hữu trước khi làm nóng pool; nếu lỗi, Clear vẫn trả được mọi khối đã tạo.
            for (int i = 0; i < _boxes.Length; i++) _boxes[i] = boxes[i];
            _paths = paths;
            _road.Initialize(paths, roadCapacity);
            _cubeFactory.Prewarm(Math.Max(0, Math.Min(totalSlices, totalSlots) - totalCubes));
            _sliceFactory.Prewarm(totalSlices);
            bool unsupported = groupBlocked;
            for (int i = 0; i < _boxes.Length; i++)
            {
                var box = boxes[i];
                box.Initialize(i, level.Boxes[i], paths[routes[i].PathId], routes[i].Distance, groupBlocked);
                unsupported |= box.HasUnsupportedRules;
                for (int j = 0; j < box.Count; j++)
                    unsupported |= box.Cubes[j].NumLock != 0 ||
                        box.Cubes[j].GroupKeyId != 0 || box.Cubes[j].Type > 200;
            }
            // Mỗi ô trong mảng là một lát tái sử dụng, không phải ID cố định của khối.
            // Tạo sẵn toàn bộ lát để Tick không phải thuê hoặc ánh xạ đối tượng mỗi frame.
            for (int i = 0; i < _slices.Length; i++)
            {
                var slice = _sliceFactory.Create(1);
                _slices[i] = slice;
                if (layout != null) slice.CachedTransform.SetParent(layout.GeneratedRoot, false);
                slice.Deactivate();
            }
            Generation++;
            _emissionOrder = 0;
            TotalUnits = _slices.Length;
            CompletedUnits = CompletedBoxes = 0;
            HasUnsupportedRules = unsupported;

            ChangePuzzleState(PuzzleState.Playing);
            for (int i = 0; i < _boxes.Length; i++) CompleteBoxesThatAreReady(_boxes[i]);
            EvaluateWinOrLoss();
            ValidateInvariantsInDevelopmentBuild();
        }

        private int GetBoxCapacityInCubes(BoxType type) => type == BoxType.Long ? 6 : 4;

        public MoveResult TrySend(int boxId)
        {
            if (State.CurrentValue != PuzzleState.Playing) return MoveResult.NotPlaying;
            if ((uint)boxId >= (uint)_boxes.Length) return MoveResult.InvalidBox;
            return TrySend(_boxes[boxId]);
        }

        public MoveResult TrySend(Box source)
        {
            if (State.CurrentValue != PuzzleState.Playing) return MoveResult.NotPlaying;
            if (source == null || (uint)source.Id >= (uint)_boxes.Length || _boxes[source.Id] != source)
                return MoveResult.InvalidBox;
            if (!source.CanSend) return MoveResult.Blocked;
            int groupSlices = source.GetExposedGroupSize(out int color);
            if (groupSlices == 0) return MoveResult.HiddenOrFixed;
            var destination = FindNearestBoxThatCanReceiveColor(source.Path, source.PortDistance, color, float.MaxValue);
            int amount = destination != null ? Math.Min(groupSlices, destination.AvailableSlices) : groupSlices;
            var path = source.Path;
            var lane = GetLane(path);
            // Chỉ lấy phần vừa chỗ trống trên đường; phần thừa vẫn nằm lại trong hộp nguồn.
            amount = Math.Min(amount, RoadAvailable);
            if (amount <= 0) return MoveResult.PathFull;

            // Ghi nhận UndoMoveRecord trước khi phát qua PuzzleUndoService
            var undoRecord = _undo.BeginRecord(source, color, _emissionOrder + 1, amount, source.StoredSlices - amount);

            int remainingToEmit = amount;
            int startIndex = source.Count - 1;
            while (startIndex >= 0 && remainingToEmit > 0)
            {
                remainingToEmit -= source.Cubes[startIndex].SliceCount;
                startIndex--;
            }
            startIndex++;

            remainingToEmit = amount;
            for (int i = startIndex; i < source.Count; i++)
            {
                var cube = source.Cubes[i];
                int take = Math.Min(remainingToEmit, cube.SliceCount);
                undoRecord.EmittedCubes.Add((cube.Type, take));
                remainingToEmit -= take;
            }
            _undo.CommitRecord();

            // Giữ chỗ trên ray cho cả nhóm ngay khi nhấn. Các lát chưa phát vẫn nằm trong khối nguồn.
            source.PendingEmission = amount;
            source.EmissionOrder = ++_emissionOrder;
            source.EmissionCooldown = 0;
            _road.Reserve(path, amount);
            return MoveResult.Accepted;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0 || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime)) return;

            // Cập nhật trạng thái CanUseUndo và bộ đếm giải cứu qua PuzzleUndoService
            _undo.UpdateCanUndo(State.CurrentValue);
            _undo.TickRescue(deltaTime, () => ChangePuzzleState(PuzzleState.Failed));
            if (State.CurrentValue == PuzzleState.Failed) return;

            // Chia frame dài thành các bước nhỏ để không bỏ qua khoảng trống hoặc đảo thứ tự lát.
            while (deltaTime > 0)
            {
                float step = Math.Min(deltaTime, SimulationStep);
                SimulateStep(step);
                deltaTime -= step;
            }
            ValidateInvariantsInDevelopmentBuild();
        }

        public void UnlockColorLock(int colorId)
        {
            if (colorId <= 0) return;
            UnlockBoxesWithColor(colorId);
            CompleteBoxesThatAreReady(null);
            if (State.CurrentValue == PuzzleState.Playing) EvaluateWinOrLoss();
        }

        private void UnlockBoxesWithColor(int colorId)
        {
            for (int i = 0; i < _boxes.Length; i++)
            {
                var box = _boxes[i];
                if (box.LockColor == colorId)
                    box.LockColor = 0;
            }
        }

        #endregion

        #region Một bước mô phỏng và chuyển động trên ray

        private void SimulateStep(float deltaTime)
        {
            SelectEmittingBoxForEachPath();
            CommitFinishedReceivingSlices(deltaTime);
            CalculateAllowedSliceTravel(deltaTime * PathSpeed);
            MoveSlicesAlongPathOrBeginReceiving();
            FinishSlicesEnteringPath(deltaTime);
            StartNextSliceEmissionOnEachPath(deltaTime);
            EvaluateWinOrLoss();
        }

        private void CommitFinishedReceivingSlices(float deltaTime)
        {
            // Chốt lát đã nhận xong trước khi tìm nơi nhận mới; khay có thể vừa mở thêm chỗ.
            for (int i = 0; i < _slices.Length; i++)
            {
                var slice = _slices[i];
                if (slice.Location != SliceLocation.Receiving) continue;
                slice.ReceiveTime += deltaTime;
                if (slice.ReceiveTime < ReceiveDuration) continue;
                var box = slice.Target;
                if (box.TopCube == null || box.TopCube.SliceCount == Slice.PerCube)
                    box.AddReceivingCube(_cubeFactory.Create(slice.Type, _layout));
                box.CommitSlice();
                _undo.HandleSliceCommitted(slice, box);
                slice.Deactivate();
                CompleteBoxesThatAreReady(box);
            }
        }

        private void MoveSlicesAlongPathOrBeginReceiving()
        {
            // Lát gặp khay nhận cùng màu thì rời ray; nếu không, tiến theo khoảng đã tính.
            for (int i = 0; i < _slices.Length; i++)
            {
                var slice = _slices[i];
                if (slice.Location != SliceLocation.OnPath) continue;
                var path = slice.Path;
                float travel = _pathTravel[i];
                var receiver = FindNearestBoxThatCanReceiveColor(slice.Path, slice.Distance, slice.ColorId,
                    travel);
                if (receiver != null) BeginReceivingSlice(slice, receiver);
                else
                {
                    var lane = GetLane(path);
                    if (slice.GatePassOrder != 0 && lane?.EmittingBox != null &&
                        path.Wrap(lane.EmittingBox.PortDistance - slice.Distance) <= travel)
                        slice.GatePassOrder = 0;
                    slice.Distance = path.Wrap(slice.Distance + travel);
                    slice.Travelled += travel;
                }
            }
        }

        private float LimitSliceTravelAtEmissionGate(Slice slice, float travel)
        {
            // Khi có khay đang phát lát, giữ các lát khác trước miệng phát một khoảng SliceSpacing.
            var path = slice.Path;
            var lane = GetLane(path);
            if (lane == null || lane.EmittingBox == null) return travel;
            var source = lane.EmittingBox;
            float toPort = path.Wrap(source.PortDistance - slice.Distance);
            // Lát đã đi qua cổng lúc cổng đóng vẫn được tiếp tục chạy.
            if (toPort <= DistanceTolerance || slice.GatePassOrder == source.EmissionOrder) return travel;
            return Math.Min(travel, Math.Max(0, toPort - SliceSpacing*3));
        }

        private void CalculateAllowedSliceTravel(float travel)
        {
            // _leaders[i] là lát gần nhất phía trước lát i trên cùng ray, kể cả khi qua điểm nối vòng.
            // _pathTravel[i] bắt đầu từ tốc độ thường rồi bị giới hạn bởi cổng và khoảng cách tới leader.
            int count = 0;
            for (int i = 0; i < _slices.Length; i++)
            {
                var slice = _slices[i];
                _leaders[i] = -1;
                if (slice.Location != SliceLocation.OnPath) { _pathTravel[i] = 0; continue; }
                count++;
                var path = slice.Path;
                _pathTravel[i] = LimitSliceTravelAtEmissionGate(slice, travel);
                float gap = path.Length;
                for (int j = 0; j < _slices.Length; j++)
                {
                    var leader = _slices[j];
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
                for (int i = 0; i < _slices.Length; i++)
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

        #endregion

        #region Phát lát từ khay nguồn lên ray

        private void FinishSlicesEnteringPath(float deltaTime)
        {
            // Chuyển lát đã bay xong từ phần giữ chỗ (Reserved) sang phần đang chiếm ray (Occupied).
            for (int i = 0; i < _slices.Length; i++)
            {
                var slice = _slices[i];
                if (slice.Location != SliceLocation.Emitting) continue;
                slice.EmissionTime += deltaTime;
                if (slice.EmissionTime < EmissionDuration) continue;
                // Kiểm tra lại chỗ đáp thực tế vì các lát trên ray có thể đã dừng.
                if (!HasSpaceForLandingSlice(slice)) { slice.EmissionTime = EmissionDuration; continue; }
                var path = slice.Path;
                var source = slice.Source;
                _road.PromoteReservedToOccupied(path);
                source.EmittingSlices--;
                slice.Location = SliceLocation.OnPath;
                // Đáp tại miệng khay; lát chỉ bắt đầu chạy trên ray ở bước mô phỏng sau.
                slice.Travelled = 0;
                slice.Distance = path.Wrap(source.PortDistance);
            }
        }

        private void SelectEmittingBoxForEachPath()
        {
            // Mỗi ray chỉ có một khay được phát lát tại một thời điểm; chọn theo thứ tự nhấn.
            for (int p = 0; p < _road.LaneCount; p++)
            {
                var lane = _road.GetLane(p);
                var path = lane.Path;
                if (lane.EmittingBox != null && !lane.EmittingBox.IsEmitting)
                    lane.EmittingBox = null;
                if (lane.EmittingBox == null)
                {
                    long order = long.MaxValue;
                    for (int b = 0; b < _boxes.Length; b++)
                    {
                        var box = _boxes[b];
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
                            if (toPort < SliceSpacing) slice.GatePassOrder = source.EmissionOrder;
                        }
                    }
                }
            }
        }

        private void StartNextSliceEmissionOnEachPath(float deltaTime)
        {
            // Chỉ phát lát tiếp theo khi hết cooldown và còn khoảng trống ở miệng ray.
            for (int p = 0; p < _road.LaneCount; p++)
            {
                var lane = _road.GetLane(p);
                if (lane.EmittingBox == null) continue;
                var source = lane.EmittingBox;
                source.EmissionCooldown = Math.Max(0, source.EmissionCooldown - deltaTime);
                if (source.PendingEmission == 0 || source.EmissionCooldown > DistanceTolerance ||
                    !HasSpaceToEmitNextSlice(source)) continue;
                StartEmittingNextSlice(source);
            }
        }

        private bool HasSpaceToEmitNextSlice(Box source)
        {
            var path = source.Path;
            for (int i = 0; i < _slices.Length; i++)
            {
                var slice = _slices[i];
                if (slice.Path != source.Path) continue;
                float position;
                if (slice.Location == SliceLocation.OnPath)
                    position = slice.Distance + LimitSliceTravelAtEmissionGate(slice, PathSpeed * EmissionDuration);
                else if (slice.Location == SliceLocation.Emitting)
                    position = slice.Distance + PathSpeed * slice.EmissionTime;
                else continue;
                // Dự đoán khoảng cách tại điểm đáp, kể cả lát còn đang bay từ khay lên ray.
                float gap = path.Wrap(position - source.PortDistance);
                if (Math.Min(gap, path.Length - gap) + DistanceTolerance < SliceSpacing) return false;
            }
            return true;
        }

        private bool HasSpaceForLandingSlice(Slice landing)
        {
            var path = landing.Path;
            for (int i = 0; i < _slices.Length; i++)
            {
                var slice = _slices[i];
                if (slice.Location != SliceLocation.OnPath || slice.Path != landing.Path) continue;
                float gap = path.Wrap(slice.Distance - landing.Distance);
                if (Math.Min(gap, path.Length - gap) + DistanceTolerance < SliceSpacing) return false;
            }
            return true;
        }

        private void StartEmittingNextSlice(Box source)
        {
            // Lấy một lát rảnh từ pool; khối nguồn chỉ rời khay khi đã phát hết 10 lát.
            int free = 0;
            while (free < _slices.Length && _slices[free].Location != SliceLocation.Inactive) free++;
            if (free == _slices.Length) throw new InvalidOperationException("Slice buffer exhausted.");
            var cube = source.TopCube;
            int slot = cube.SlotIndex * Slice.PerCube + cube.SliceCount - 1;
            var slice = _slices[free];
            _sliceFactory.Configure(slice, cube.Type);
            slice.BeginEmission(cube.Type, source, slot);
            _undo.TrackActiveSlice(slice, source);
            source.EmissionCooldown = SliceSpacing / PathSpeed;
            var emptiedCube = source.PopSlice();
            if (emptiedCube != null) emptiedCube.ReturnToPool();
        }

        #endregion

        #region Tìm khay nhận và chuyển lát vào khay

        private Box FindNearestBoxThatCanReceiveColor(PathRuntime path, float from, int color, float maxTravel)
        {
            // Tìm khay hợp màu gần nhất theo chiều chạy, kể cả khay đã phát lát.
            // Khay ngay tại vị trí hiện tại chỉ được gặp lại sau một vòng, không hút lát vừa đáp.
            Box best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < _boxes.Length; i++)
            {
                var box = _boxes[i];
                if (box.Path != path || !box.CanReceiveColor(color)) continue;
                float distance = path.Wrap(box.PortDistance - from);
                if (distance <= DistanceTolerance) distance = path.Length;
                if (distance > maxTravel || distance >= bestDistance) continue;
                best = box;
                bestDistance = distance;
            }
            return best;
        }

        private void BeginReceivingSlice(Slice slice, Box target)
        {
            // Lát rời ray ngay khi bắt đầu hút vào khay; thời gian nhận được xử lý ở bước sau.
            _road.ReleaseOccupied(slice.Path);
            slice.BeginReceive(target);
        }

        #endregion

        #region Hoàn thành khay và xác định thắng thua

        private void CompleteBoxesThatAreReady(Box box)
        {
            if (_checkingCompletion) return;
            _checkingCompletion = true;
            try
            {
                if (box != null && !TryCompleteFullSingleColorBox(box)) return;
                // Hoàn thành một màu có thể mở khóa khay khác đã đầy; duyệt tiếp mà không gọi đệ quy.
                bool changed;
                do
                {
                    changed = false;
                    for (int i = 0; i < _boxes.Length; i++) changed |= TryCompleteFullSingleColorBox(_boxes[i]);
                } while (changed);
            }
            finally { _checkingCompletion = false; }
        }

        private bool TryCompleteFullSingleColorBox(Box box)
        {
            // Chỉ khay đầy một màu mới hoàn thành; ghi tiến độ trước khi phát hiệu ứng.
            if (!box.TryComplete()) return false;
            var command = new DoneBoxCommand
            {
                Box = box,
                Position = new Vector3(box.transform.position.x, box.TopCube.transform.position.y, box.transform.position.z),
                Rotation = box.transform.rotation
            };
            CompletedBoxes++;
            CompletedUnits += box.StoredSlices;
            box.ReleaseCubes();
            UnlockBoxesWithColor(box.CompletedColor);
            // Lỗi hiệu ứng không được đảo ngược tiến độ hoặc thao tác mở khóa.
            if (_publisher != null) try { _publisher.Publish(command); }
            catch (Exception error) { Debug.LogException(error); }
            return true;
        }

        private void EvaluateWinOrLoss()
        {
            if (State.CurrentValue != PuzzleState.Playing && !_undo.IsWaitingUndoRescue.Value) return;
            if (CompletedUnits == TotalUnits)
            {
                _undo.CancelRescue();
                ChangePuzzleState(PuzzleState.Won);
                return;
            }
            if (HasUnsupportedRules) return;
            // Đợi các lát đang phát/đang nhận xong rồi mới xét kẹt, vì chúng còn có thể mở chỗ.
            for (int i = 0; i < _boxes.Length; i++) if (_boxes[i].IsEmitting) return;
            for (int i = 0; i < _slices.Length; i++)
                if (_slices[i].Location == SliceLocation.Receiving) return;

            // Kiểm tra điều kiện kẹt: đường ray đầy và không khay nào nhận được
            bool isJammed = false;
            if (RoadOccupied.Value >= RoadCapacity && RoadReserved <= 0)
            {
                bool anyCanReceive = false;
                for (int i = 0; i < _slices.Length; i++)
                {
                    var slice = _slices[i];
                    if (slice.Location != SliceLocation.OnPath) continue;
                    for (int b = 0; b < _boxes.Length; b++)
                    {
                        if (_boxes[b].Path == slice.Path && _boxes[b].CanReceiveColor(slice.ColorId))
                        {
                            anyCanReceive = true;
                            break;
                        }
                    }
                    if (anyCanReceive) break;
                }
                if (!anyCanReceive)
                    isJammed = true;
            }

            _undo.EvaluateJamRescue(isJammed, State.CurrentValue, () => ChangePuzzleState(PuzzleState.Failed));
        }

        private void ChangePuzzleState(PuzzleState state)
        {
            if (_state.Value == state) return;
            _state.Value = state;
            if (state != PuzzleState.Playing)
            {
                _undo.CancelRescue();
                _undo.InvalidateRecord();
            }



        }

        public bool CanUndo() => _undo.CanUndo(State.CurrentValue);

        public UniTask<bool> ExecuteUndoWithAnimationAsync(MapBuilder layout = null, CancellationToken cancellationToken = default)
        {
            var targetLayout = layout != null ? layout : _layout;
            return _undo.ExecuteUndoWithAnimationAsync(_road, _cubeFactory, targetLayout, () => EvaluateWinOrLoss(), State.CurrentValue, cancellationToken);
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        [System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        private void ValidateInvariantsInDevelopmentBuild() => ValidateInvariants();

        /// <summary>Kiểm tra tổng lát không đổi; lát chờ phát chỉ được tính trong khối nguồn.</summary>
        public void ValidateInvariants()
        {
            // Tổng bảo toàn = lát ở khay hoàn thành + lát còn trong khay + lát đang di chuyển/nhận.
            int conserved = CompletedUnits;
            for (int b = 0; b < _boxes.Length; b++)
            {
                var box = _boxes[b];
                int stored = 0, emitting = 0, receiving = 0;
                for (int c = 0; c < box.Count; c++)
                {
                    var cube = box.Cubes[c];
                    if (cube == null || cube.Box != box || cube.SlotIndex != c || cube.SliceCount < 1 || cube.SliceCount > Slice.PerCube)
                        throw new InvalidOperationException("Invalid cube ownership or slice count.");
                    stored += cube.SliceCount;
                }
                for (int s = 0; s < _slices.Length; s++)
                {
                    var slice = _slices[s];
                    if (slice.Location == SliceLocation.Emitting && slice.Source == box) emitting++;
                    if (slice.Location == SliceLocation.Receiving && slice.Target == box)
                    {
                        receiving++;
                        if (slice.ColorId != box.ReservedColor) throw new InvalidOperationException("Reservation color mismatch.");
                    }
                }
                if (stored != box.StoredSlices || emitting != box.EmittingSlices || receiving != box.ReservedSlices ||
                    box.PendingEmission < 0 || box.PendingEmission > stored || box.AvailableSlices < 0 ||
                    (receiving == 0 && box.ReservedColor != 0))
                    throw new InvalidOperationException("Box counters are inconsistent.");
                conserved += stored;
            }
            for (int s = 0; s < _slices.Length; s++)
            {
                var slice = _slices[s];
                if (slice.Location == SliceLocation.Inactive) continue;
                if (slice.Path == null || slice.Source == null ||
                    (slice.Location == SliceLocation.Receiving && slice.Target == null))
                    throw new InvalidOperationException("Active slice has no owner/path.");
                conserved++;
            }
            _road.ValidateInvariants(_boxes, _slices);
            if (conserved != TotalUnits) throw new InvalidOperationException("Slice conservation failed.");
        }

        public void Clear()
        {
            Generation++;
            _undo.Clear();
            foreach (var slice in _slices)
                if (slice != null) slice.ReturnToPool();
            foreach (var box in _boxes)
            {
                if (box == null) continue;
                box.ReleaseCubes();
                box.ResetState();
            }
            _road.Reset();
            _boxes = Array.Empty<Box>();
            _layout = null;
            _emissionOrder = 0;
            _slices = Array.Empty<Slice>();
            _paths = Array.Empty<PathRuntime>();
            _pathTravel = Array.Empty<float>();
            _leaderGap = Array.Empty<float>();
            _leaders = Array.Empty<int>();
            TotalUnits = CompletedUnits = CompletedBoxes = 0;
            HasUnsupportedRules = false;
            _isBound = false;
            ChangePuzzleState(PuzzleState.Playing);
        }

        #endregion
    }
}
