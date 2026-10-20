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

    public sealed class UndoMoveRecord
    {
        public Box SourceBox;
        public int ColorId;
        public long EmissionOrder;
        public int TotalSlicesSent;
        public int RemainingSlicesAfterSend;
        public readonly List<(int CubeType, int SliceCount)> EmittedCubes = new();
        public readonly List<Slice> ActiveSlices = new();
        public readonly Dictionary<Box, int> CommittedSlicesByTarget = new();

        public void Reset()
        {
            SourceBox = null;
            ColorId = 0;
            EmissionOrder = 0;
            TotalSlicesSent = 0;
            RemainingSlicesAfterSend = 0;
            EmittedCubes.Clear();
            ActiveSlices.Clear();
            CommittedSlicesByTarget.Clear();
        }
    }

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
        private PathLane[] _lanes = Array.Empty<PathLane>();
        private readonly Dictionary<PathRuntime, PathLane> _laneByPath = new();

        public PathLane GetLane(PathRuntime path)
        {
            if (path != null && _laneByPath.TryGetValue(path, out var lane))
                return lane;
            return null;
        }
        private float[] _pathTravel = Array.Empty<float>();
        private float[] _leaderGap = Array.Empty<float>();
        private int[] _leaders = Array.Empty<int>();
        [Inject] private readonly ICommandPublisher _publisher;
        private readonly ICubeFactory _cubeFactory;
        private readonly ISliceFactory _sliceFactory;
        private MapBuilder _layout;
        private bool _checkingCompletion;
        private readonly UndoMoveRecord _cachedUndoRecord = new();
        private UndoMoveRecord _lastUndoRecord;
        private bool _isWaitingUndoRescue;
        private float _undoRescueTimer;
        public const float UndoRescueDuration = 5f;

        public ReactiveProperty<bool> IsWaitingUndoRescue { get; } = new(false);
        public ReactiveProperty<bool> CanUseUndo { get; } = new(false);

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
        public int RoadCapacity { get; set; }
        public int Generation { get; private set; }

        // Capacity is measured in slices; the HUD displays whole cube slots.
        public bool TryAddExtraSlots(int expectedGeneration)
        {
            if (Generation != expectedGeneration || State.CurrentValue != PuzzleState.Playing)
                return false;
            RoadCapacity = checked(RoadCapacity + 2 * Slice.PerCube);
            if (_isWaitingUndoRescue)
            {
                _isWaitingUndoRescue = false;
                IsWaitingUndoRescue.Value = false;
                _undoRescueTimer = 0f;
            }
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

            _lastUndoRecord = null;
            CompleteBoxesThatAreReady(box);
            EvaluateWinOrLoss();
            ValidateInvariantsInDevelopmentBuild();
            return true;
        }

        public bool TryShuffleBox(Box box, int expectedGeneration) => TrySwapBox(box, expectedGeneration);

        public ReactiveProperty<int> RoadOccupied { get; } = new();
        public int RoadReserved { get; private set; }
        public int RoadAvailable => RoadCapacity - RoadOccupied.Value - RoadReserved;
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
            _lanes = new PathLane[paths.Length];
            _laneByPath.Clear();
            for (int i = 0; i < paths.Length; i++)
            {
                var lane = new PathLane(paths[i]);
                _lanes[i] = lane;
                _laneByPath[paths[i]] = lane;
            }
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
            for (int i = 0; i < _lanes.Length; i++) _lanes[i].Reset();
            RoadCapacity = roadCapacity;
            Generation++;
            RoadOccupied.Value = RoadReserved = 0;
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

            // Ghi nhận UndoMoveRecord trước khi phát (tái sử dụng instance để tránh GC Allocation)
            _cachedUndoRecord.Reset();
            _cachedUndoRecord.SourceBox = source;
            _cachedUndoRecord.ColorId = color;
            _cachedUndoRecord.EmissionOrder = _emissionOrder + 1;
            _cachedUndoRecord.TotalSlicesSent = amount;
            _cachedUndoRecord.RemainingSlicesAfterSend = source.StoredSlices - amount;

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
                _cachedUndoRecord.EmittedCubes.Add((cube.Type, take));
                remainingToEmit -= take;
            }
            _lastUndoRecord = _cachedUndoRecord;

            // Giữ chỗ trên ray cho cả nhóm ngay khi nhấn. Các lát chưa phát vẫn nằm trong khối nguồn.
            source.PendingEmission = amount;
            source.EmissionOrder = ++_emissionOrder;
            source.EmissionCooldown = 0;
            if (lane != null) lane.Reserved += amount;
            RoadReserved += amount;
            return MoveResult.Accepted;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0 || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime)) return;

            // Cập nhật trạng thái CanUseUndo theo thời gian thực khi lát/khối đang di chuyển
            CanUseUndo.Value = CanUndo();

            if (_isWaitingUndoRescue)
            {
                _undoRescueTimer -= deltaTime;
                if (_undoRescueTimer <= 0f)
                {
                    _isWaitingUndoRescue = false;
                    IsWaitingUndoRescue.Value = false;
                    ChangePuzzleState(PuzzleState.Failed);
                    return;
                }
            }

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
                if (_lastUndoRecord != null && _lastUndoRecord.ActiveSlices.Remove(slice))
                {
                    if (!_lastUndoRecord.CommittedSlicesByTarget.ContainsKey(box))
                        _lastUndoRecord.CommittedSlicesByTarget[box] = 0;
                    _lastUndoRecord.CommittedSlicesByTarget[box]++;
                }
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
                var lane = GetLane(path);
                if (lane != null)
                {
                    lane.Reserved--;
                    lane.Occupied++;
                }
                RoadReserved--;
                RoadOccupied.Value++;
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
            for (int p = 0; p < _lanes.Length; p++)
            {
                var lane = _lanes[p];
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
            for (int p = 0; p < _lanes.Length; p++)
            {
                var lane = _lanes[p];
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
            if (_lastUndoRecord != null && _lastUndoRecord.SourceBox == source && _lastUndoRecord.EmissionOrder == source.EmissionOrder)
            {
                _lastUndoRecord.ActiveSlices.Add(slice);
            }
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
            var lane = GetLane(slice.Path);
            if (lane != null) lane.Occupied--;
            RoadOccupied.Value--;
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
            if (State.CurrentValue != PuzzleState.Playing && !_isWaitingUndoRescue) return;
            if (CompletedUnits == TotalUnits)
            {
                if (_isWaitingUndoRescue)
                {
                    _isWaitingUndoRescue = false;
                    IsWaitingUndoRescue.Value = false;
                }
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

            if (isJammed)
            {
                if (CanUndo())
                {
                    if (!_isWaitingUndoRescue)
                    {
                        _isWaitingUndoRescue = true;
                        IsWaitingUndoRescue.Value = true;
                        _undoRescueTimer = UndoRescueDuration;
                    }
                }
                else
                {
                    if (_isWaitingUndoRescue)
                    {
                        _isWaitingUndoRescue = false;
                        IsWaitingUndoRescue.Value = false;
                    }
                    ChangePuzzleState(PuzzleState.Failed);
                }
            }
            else
            {
                if (_isWaitingUndoRescue)
                {
                    _isWaitingUndoRescue = false;
                    IsWaitingUndoRescue.Value = false;
                }
            }
        }

        private void ChangePuzzleState(PuzzleState state)
        {
            if (_state.Value == state) return;
            _state.Value = state;
            if (state != PuzzleState.Playing)
            {
                _isWaitingUndoRescue = false;
                IsWaitingUndoRescue.Value = false;
                CanUseUndo.Value = false;
            }



        }

        public bool CanUndo()
        {
            if (_lastUndoRecord == null || _lastUndoRecord.SourceBox == null)
                return false;

            if (State.CurrentValue != PuzzleState.Playing && !_isWaitingUndoRescue)
                return false;

            var source = _lastUndoRecord.SourceBox;
            if (source.IsCompleted || source.IsLocked)
                return false;

            // Điều kiện: Khay A chưa có màu khác đi vào (chưa nhận thêm lát nào và không có lát đang đặt chỗ)
            int currentUnemittedFromRecord = source.PendingEmission;
            int currentBaseSlices = source.StoredSlices - currentUnemittedFromRecord;
            if (source.ReservedSlices > 0 || currentBaseSlices != _lastUndoRecord.RemainingSlicesAfterSend)
                return false;

            // Điều kiện: Không có Khay B nào nhận lát của đợt này mà đã đóng nắp (IsCompleted)
            foreach (var kvp in _lastUndoRecord.CommittedSlicesByTarget)
            {
                if (kvp.Key != null && kvp.Key.IsCompleted)
                    return false;
            }

            return true;
        }

        public async UniTask<bool> ExecuteUndoWithAnimationAsync(MapBuilder layout = null, CancellationToken cancellationToken = default)
        {
            if (!CanUndo()) return false;

            var record = _lastUndoRecord;
            _lastUndoRecord = null;
            CanUseUndo.Value = false;

            if (_isWaitingUndoRescue)
            {
                _isWaitingUndoRescue = false;
                IsWaitingUndoRescue.Value = false;
                _undoRescueTimer = 0f;
            }

            var source = record.SourceBox;
            var emptiedCubes = new List<Cube>();

            // 1. Tạm dừng di chuyển: Hủy số lượng lát đang chờ nhả tại Khay A
            int cancelledPending = source.CancelPendingEmission();
            var sourceLane = GetLane(source.Path); if (sourceLane != null) sourceLane.Reserved -= cancelledPending;
            RoadReserved -= cancelledPending;

            // Thu hồi các lát chưa phát còn nằm trong Khay A (nếu có)
            source.RemoveUnemittedSlices(record.RemainingSlicesAfterSend, emptiedCubes);

            // 2. Chạy hiệu ứng Fade Out / Scale Out (0.2s) cho các Slice trên ray và Cube nhận ở Khay B
            var fadeOutTasks = new List<UniTask>();

            for (int i = 0; i < record.ActiveSlices.Count; i++)
            {
                var slice = record.ActiveSlices[i];
                if (slice != null && slice.gameObject.activeInHierarchy)
                {
                    var tr = slice.CachedTransform;
                    var task = LMotion.Create(tr.localScale, Vector3.zero, 0.2f)
                        .WithEase(Ease.InQuad)
                        .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                        .Bind(tr, static (s, t) => { if (t != null) t.localScale = s; })
                        .ToUniTask(cancellationToken);
                    fadeOutTasks.Add(task);
                }
            }

            foreach (var kvp in record.CommittedSlicesByTarget)
            {
                var targetBox = kvp.Key;
                if (targetBox != null && targetBox.TopCube != null && targetBox.TopCube.gameObject.activeInHierarchy)
                {
                    var tr = targetBox.TopCube.CachedTransform;
                    var task = LMotion.Create(tr.localScale, Vector3.zero, 0.2f)
                        .WithEase(Ease.InQuad)
                        .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                        .Bind(tr, static (s, t) => { if (t != null) t.localScale = s; })
                        .ToUniTask(cancellationToken);
                    fadeOutTasks.Add(task);
                }
            }

            try
            {
                if (fadeOutTasks.Count > 0)
                {
                    await UniTask.WhenAll(fadeOutTasks);
                }
            }
            catch (OperationCanceledException) { }

            // 3. Thu hồi Slice về pool, giảm các bộ đếm Road
            for (int i = 0; i < record.ActiveSlices.Count; i++)
            {
                var slice = record.ActiveSlices[i];
                if (slice == null) continue;

                if (slice.Location == SliceLocation.Emitting)
                {
                    source.CancelEmittingSlice();
                    var sliceLane = GetLane(slice.Path); if (sliceLane != null) sliceLane.Reserved--;
                    RoadReserved--;
                    slice.Deactivate();
                }
                else if (slice.Location == SliceLocation.OnPath)
                {
                    var sliceLane = GetLane(slice.Path); if (sliceLane != null) sliceLane.Occupied--;
                    RoadOccupied.Value--;
                    slice.Deactivate();
                }
                else if (slice.Location == SliceLocation.Receiving)
                {
                    slice.Target.CancelReservedSlice();
                    slice.Deactivate();
                }
            }

            // Thu hồi committed slices ở các khay đích
            foreach (var kvp in record.CommittedSlicesByTarget)
            {
                var targetBox = kvp.Key;
                int count = kvp.Value;
                if (targetBox != null)
                {
                    targetBox.RemoveCommittedSlices(count, emptiedCubes);
                    if (targetBox.TopCube != null)
                    {
                        targetBox.TopCube.SetSliceCount(targetBox.TopCube.SliceCount);
                    }
                }
            }

            for (int i = 0; i < emptiedCubes.Count; i++)
            {
                emptiedCubes[i].ReturnToPool();
            }
            emptiedCubes.Clear();

            if (sourceLane != null && sourceLane.EmittingBox == source && !source.IsEmitting)
            {
                sourceLane.EmittingBox = null;
            }

            // 4. Khôi phục Cube tại Khay A và Scale/Fade In (0.25s Ease.OutBack)
            var restoredCubes = new List<Cube>();
            var targetLayout = layout != null ? layout : _layout;
            for (int i = 0; i < record.EmittedCubes.Count; i++)
            {
                var (cubeType, sliceCount) = record.EmittedCubes[i];
                var cube = _cubeFactory.Create(cubeType, targetLayout);
                source.RestoreCubeFromUndo(cube, sliceCount);
                restoredCubes.Add(cube);
            }

            var fadeInTasks = new List<UniTask>();
            for (int i = 0; i < restoredCubes.Count; i++)
            {
                var cube = restoredCubes[i];
                var tr = cube.CachedTransform;
                Vector3 targetScale = tr.localScale;
                tr.localScale = Vector3.zero;

                var task = LMotion.Create(Vector3.zero, targetScale, 0.25f)
                    .WithEase(Ease.OutBack)
                    .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                    .Bind(tr, static (s, t) => { if (t != null) t.localScale = s; })
                    .ToUniTask(cancellationToken);
                fadeInTasks.Add(task);
            }

            try
            {
                if (fadeInTasks.Count > 0)
                {
                    await UniTask.WhenAll(fadeInTasks);
                }
            }
            catch (OperationCanceledException)
            {
                for (int i = 0; i < restoredCubes.Count; i++)
                {
                    var cube = restoredCubes[i];
                    if (cube != null)
                        cube.SetSliceCount(cube.SliceCount);
                }
            }

            EvaluateWinOrLoss();
            ValidateInvariantsInDevelopmentBuild();
            return true;
        }

        #endregion

        #region Kiểm tra tính nhất quán và dọn màn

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
            int roadOccupied = 0, roadReserved = 0;
            for (int p = 0; p < _lanes.Length; p++)
            {
                // Reserved gồm lát còn chờ trong khay và lát đang bay lên ray; Occupied chỉ gồm lát trên ray.
                int occupied = 0, reserved = 0;
                var lane = _lanes[p];
                var path = lane.Path;
                for (int b = 0; b < _boxes.Length; b++)
                    if (_boxes[b].Path == path) reserved += _boxes[b].PendingEmission;
                for (int s = 0; s < _slices.Length; s++)
                {
                    var slice = _slices[s];
                    if (slice.Path != path) continue;
                    if (slice.Location == SliceLocation.OnPath) occupied++;
                    else if (slice.Location == SliceLocation.Emitting) reserved++;
                }
                if (occupied != lane.Occupied || reserved != lane.Reserved)
                    throw new InvalidOperationException("Path occupancy/reservation mismatch.");
                roadOccupied += occupied;
                roadReserved += reserved;
            }
            if (roadOccupied != RoadOccupied.Value || roadReserved != RoadReserved || RoadAvailable < 0)
                throw new InvalidOperationException("Level road capacity/reservation mismatch.");
            if (conserved != TotalUnits) throw new InvalidOperationException("Slice conservation failed.");
        }

        public void Clear()
        {
            Generation++;
            _lastUndoRecord = null;
            _isWaitingUndoRescue = false;
            IsWaitingUndoRescue.Value = false;
            CanUseUndo.Value = false;
            _undoRescueTimer = 0f;
            foreach (var slice in _slices)
                if (slice != null) slice.ReturnToPool();
            foreach (var box in _boxes)
            {
                if (box == null) continue;
                box.ReleaseCubes();
                box.ResetState();
            }
            for (int i = 0; i < _lanes.Length; i++) _lanes[i].Reset();
            _lanes = Array.Empty<PathLane>();
            _laneByPath.Clear();
            _boxes = Array.Empty<Box>();
            _layout = null;
            _emissionOrder = 0;
            _slices = Array.Empty<Slice>();
            _paths = Array.Empty<PathRuntime>();
            _pathTravel = Array.Empty<float>();
            _leaderGap = Array.Empty<float>();
            _leaders = Array.Empty<int>();
            TotalUnits = CompletedUnits = CompletedBoxes = 0;
            RoadCapacity = RoadOccupied.Value = RoadReserved = 0;
            HasUnsupportedRules = false;
            _isBound = false;
            ChangePuzzleState(PuzzleState.Playing);
        }

        #endregion
    }
}
