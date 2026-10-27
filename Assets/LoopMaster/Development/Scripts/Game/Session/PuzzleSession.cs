using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LoopMaster.Core.Actor.Box;
using LoopMaster.Core.Actor.Path;
using LoopMaster.Core.Data;
using LoopMaster.Development.Scripts.Game.Boxs;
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

    /// <summary>
    /// Điều phối chính (Coordinator) của phiên giải đố: kết nối RoadLedger, PathTrafficSystem,
    /// SliceConveyor, PuzzleRuleEvaluator và PuzzleUndoService để vận hành gameplay.
    /// </summary>
    public sealed class PuzzleSession
    {
        #region Hằng số và trường dữ liệu

        public const float PathSpeed = 3.5f;
        /// <summary>Thời gian bay cố định của Slice (0.4s) cho cả nhảy ra băng chuyền và nhảy vào hộp.</summary>
        public const float SliceJumpTime = 0.4f;
        public const float ReceiveDuration = SliceJumpTime;
        public const float EmissionDuration = SliceJumpTime/2.0f;
        /// <summary>Khoảng cách thời gian giữa 2 lát khi nhả ở tốc độ thường (50ms).</summary>
        public const float NormalSliceInterval = 0.025f;
        /// <summary>Khoảng cách thời gian giữa 2 lát khi ở chế độ Speed-Up (32ms).</summary>
        public const float SpeedUpSliceInterval = 0.032f;
        /// <summary>Độ trễ chờ ổn định sau khi lát cuối cùng ra khỏi hộp (300ms).</summary>
        public const float PostReleaseDelay = 0.15f;
        public const float SliceSpacing = PathTrafficSystem.SliceSpacing;
        /// <summary>
        /// Thời gian chậm dần rồi dừng hẳn khi đã nhận diện thua, trước khi chốt state Failed.
        /// BoardController tween Time.timeScale theo đúng khoảng này; session chỉ đếm thời gian thực
        /// để chốt thua nên vẫn test được mà không cần LitMotion.
        /// </summary>
        public const float DefeatSlowdownDuration = 3f;
        private const float SimulationStep = SliceSpacing / PathSpeed * 0.5f;

        private long _emissionOrder;
        private Box[] _boxes = Array.Empty<Box>();
        private PathRuntime[] _paths = Array.Empty<PathRuntime>();
        private float _defeatSlowdownTimer;
        private readonly ReactiveProperty<bool> _isLosing = new(false);

        [Inject] private readonly ICommandPublisher _publisher;
        private readonly ICubeFactory _cubeFactory;
        private readonly ISliceFactory _sliceFactory;
        private MapBuilder _layout;

        private readonly RoadLedger _road = new();
        private readonly PathTrafficSystem _traffic = new();
        private readonly SliceConveyor _conveyor = new();
        private readonly PuzzleRuleEvaluator _rules = new();
        private readonly PuzzleUndoService _undo = new();

        private readonly ReactiveProperty<PuzzleState> _state = new(PuzzleState.Playing);
        private bool _isBound;
        private IDisposable _slotOccupiedSubscription;

        #endregion

        #region Thuộc tính công khai và kết nối hệ thống con

        public RoadLedger Road => _road;
        public PathTrafficSystem Traffic => _traffic;
        public SliceConveyor Conveyor => _conveyor;
        public PuzzleRuleEvaluator Rules => _rules;
        public PuzzleUndoService Undo => _undo;

        public ReadOnlyReactiveProperty<PuzzleState> State => _state;
        public ReactiveProperty<bool> CanUseUndo => _undo.CanUseUndo;

        /// <summary>
        /// Đang chạy pha chậm dần để thua: chuyển động giảm tốc về 0 nhưng state vẫn là
        /// <see cref="PuzzleState.Playing"/> cho tới khi dừng hẳn. Mọi thao tác đều bị chặn trong pha này.
        /// </summary>
        public ReadOnlyReactiveProperty<bool> IsLosing => _isLosing;

        /// <summary>
        /// Bắn ra khi một lát bắt đầu nhảy từ khay ra băng chuyền (JumpToTransfer).
        /// Dùng cho âm thanh pop-out và rung phản hồi ở lớp trình bày.
        /// </summary>
        public event Action SliceEmitted;

        /// <summary>
        /// Bắn ra khi một lát bắt đầu nhảy từ băng chuyền vào khay nhận (JumpToBox),
        /// kèm chỉ số combo (0, 1, 2...) để tăng pitch âm thanh pop-in và kích hoạt rung.
        /// </summary>
        public event Action<int> SliceReceiving;

        /// <summary>
        /// Bắn ra khi một lát được chốt xong vào khay nhận (một lần/lát, không phải mỗi frame).
        /// Dùng cho âm thanh/feedback ở lớp trình bày; session không tự gọi audio để giữ test được.
        /// </summary>
        public event Action SliceCommitted;

        /// <summary>Thời gian thực còn lại của pha chậm dần (0 khi không ở pha này).</summary>
        public float DefeatSlowdownRemaining =>
            _isLosing.Value ? Mathf.Clamp(_defeatSlowdownTimer, 0f, DefeatSlowdownDuration) : 0f;

        public int RoadCapacity => _road.RoadCapacity;

        /// <summary>
        /// Số ô (tính theo cube) đang bị chiếm trên đường ray. Một cube đã bắt đầu nhả
        /// được tính là một ô nguyên vẹn, nên giá trị làm tròn LÊN: 35/70 slice -> 4/7 ô.
        /// </summary>
        public ReactiveProperty<int> SlotOccupied { get; } = new(0);

        /// <summary>Tổng số ô của đường ray, tính theo cube (RoadCapacity / Slice.PerCube).</summary>
        public int SlotCapacity => SlicesToSlots(RoadCapacity);

        /// <summary>Đổi số slice sang số ô, làm tròn lên vì cube không bao giờ chiếm nửa ô.</summary>
        public static int SlicesToSlots(int slices) =>
            slices <= 0 ? 0 : (slices + Slice.PerCube - 1) / Slice.PerCube;

        public ReactiveProperty<int> RoadOccupied => _road.RoadOccupied;
        public int RoadReserved => _road.RoadReserved;
        public int RoadAvailable => _road.RoadAvailable;

        public int TotalUnits => _rules.TotalUnits;
        public int CompletedUnits => _rules.CompletedUnits;
        public int CompletedBoxes => _rules.CompletedBoxes;
        public bool HasUnsupportedRules => _rules.HasUnsupportedRules;

        public int Generation { get; private set; }
        public ReadOnlySpan<Box> Boxes => _boxes;
        public ReadOnlySpan<Slice> Slices => _conveyor.Slices;
        public ReadOnlySpan<PathRuntime> Paths => _paths;
        public ReadOnlySpan<PathLane> Lanes => _road.Lanes;

        public PathLane GetLane(PathRuntime path) => _road.GetLane(path);
        public PathLane GetLane(int index) => _road.GetLane(index);

        #endregion

        #region Khởi tạo

        public PuzzleSession(ICubeFactory cubeFactory, ISliceFactory sliceFactory, ICommandPublisher publisher = null)
        {
            _cubeFactory = cubeFactory;
            _sliceFactory = sliceFactory;
            _publisher = publisher;
        }

        public void Initialize(LevelGameData level, PathRuntime[] paths, BoxRoute[] routes, IReadOnlyList<Box> boxes, MapBuilder layout = null)
        {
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
            _boxes = new Box[boxes.Count];
            for (int i = 0; i < _boxes.Length; i++) _boxes[i] = boxes[i];
            _paths = paths;

            _road.Initialize(paths, roadCapacity);
            _traffic.Initialize(totalSlices);
            _conveyor.Initialize(totalSlices, _sliceFactory, layout);
            _rules.Initialize(totalSlices, groupBlocked);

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
            if (unsupported != _rules.HasUnsupportedRules)
                _rules.Initialize(totalSlices, unsupported);

            Generation++;
            _emissionOrder = 0;
            // Một cube chiếm nguyên một ô kể cả khi mới nhả một phần số slice của nó,
            // nên UI đếm ô bằng phép làm tròn lên (35/70 slice -> 4/7 ô).
            _slotOccupiedSubscription?.Dispose();
            _slotOccupiedSubscription = _road.RoadOccupied
                .Subscribe(occupied => SlotOccupied.Value = SlicesToSlots(occupied));

            _isLosing.Value = false;
            _defeatSlowdownTimer = 0f;
            ChangePuzzleState(PuzzleState.Playing);
            for (int i = 0; i < _boxes.Length; i++) _rules.CompleteBoxesThatAreReady(_boxes[i], _boxes, _publisher);
            EvaluateWinOrLoss();
            ValidateInvariantsInDevelopmentBuild();
        }

        private int GetBoxCapacityInCubes(BoxType type) => type == BoxType.Long ? 6 : 4;

        #endregion

        #region Tương tác người chơi

        public bool TryAddExtraSlots(int expectedGeneration)
        {
            if (Generation != expectedGeneration || State.CurrentValue != PuzzleState.Playing || _isLosing.Value)
                return false;
            _road.AddCapacity(2 * Slice.PerCube);
            return true;
        }

        /// <summary>
        /// Hồi sinh sau khi thua: cộng thêm ô trống và đưa phiên từ <see cref="PuzzleState.Failed"/>
        /// trở lại <see cref="PuzzleState.Playing"/> để người chơi đánh tiếp.
        /// Khác <see cref="TryAddExtraSlots"/>: hàm này KHÔNG phụ thuộc Generation và chấp nhận
        /// state Failed (chính là lý do người chơi cần hồi sinh).
        /// </summary>
        /// <param name="extraSlots">Số ô (cube) cộng thêm vào capacity đường ray.</param>
        public bool TryRevive(int extraSlots)
        {
            if (State.CurrentValue == PuzzleState.Won) return false;
            if (extraSlots < 0) throw new ArgumentOutOfRangeException(nameof(extraSlots));
            if (extraSlots > 0) _road.AddCapacity(extraSlots * Slice.PerCube);
            // Hồi sinh phải bỏ pha chậm dần (nếu còn) và mở khóa phiên để Tick()/TrySend() chạy lại bình thường.
            CancelDefeatSlowdown();
            if (State.CurrentValue == PuzzleState.Failed)
                ChangePuzzleState(PuzzleState.Playing);
            UpdateUndoAvailability();
            ValidateInvariantsInDevelopmentBuild();
            return true;
        }

        public bool HasAnySwapableBox()
        {
            if (State.CurrentValue != PuzzleState.Playing || _isLosing.Value) return false;
            for (int i = 0; i < _boxes.Length; i++)
                if (_boxes[i] != null && _boxes[i].CanSwap) return true;
            return false;
        }


        public bool TrySwapBox(Box box, int expectedGeneration)
        {
            if (Generation != expectedGeneration || State.CurrentValue != PuzzleState.Playing || _isLosing.Value || box == null)
                return false;
            if (!box.TrySwapCubes())
                return false;

            _undo.InvalidateRecord();
            _rules.CompleteBoxesThatAreReady(box, _boxes, _publisher);
            EvaluateWinOrLoss();
            ValidateInvariantsInDevelopmentBuild();
            return true;
        }


        public MoveResult TrySend(int boxId)
        {
            if (State.CurrentValue != PuzzleState.Playing || _isLosing.Value) return MoveResult.NotPlaying;
            if ((uint)boxId >= (uint)_boxes.Length) return MoveResult.InvalidBox;
            return TrySend(_boxes[boxId]);
        }

        public MoveResult TrySend(Box source)
        {
            if (State.CurrentValue != PuzzleState.Playing || _isLosing.Value) return MoveResult.NotPlaying;
            if (source == null || (uint)source.Id >= (uint)_boxes.Length || _boxes[source.Id] != source)
                return MoveResult.InvalidBox;
            if (!source.CanSend) return MoveResult.Blocked;
            int groupSlices = source.GetEmittableGroupSize(int.MaxValue, out int color);
            if (groupSlices == 0) return MoveResult.HiddenOrFixed;
            var destination = SliceConveyor.FindNearestBoxThatCanReceiveColor(_boxes, source.Path, source.PortDistance, color, float.MaxValue);
            int budget = destination != null ? Math.Min(groupSlices, destination.AvailableSlices) : groupSlices;
            budget = Math.Min(budget, RoadAvailable);
            // Cube không nhả nửa vời: chỉ nhả các cube trọn vẹn lọt vào chỗ trống,
            // nên cube 10 slice sẽ không đi ra khi đường chỉ còn 8 slice.
            int amount = source.GetEmittableGroupSize(budget, out _);
            if (amount <= 0) return MoveResult.PathFull;
            var path = source.Path;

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

            source.PendingEmission = amount;
            source.EmissionOrder = ++_emissionOrder;
            source.EmittedInBatch = 0;
            source.EmissionCooldown = 0;
            source.PostReleaseCooldown = 0;
            _road.Reserve(path, amount);
            _conveyor.SelectEmittingBoxForEachPath(_road, _boxes);
            return MoveResult.Accepted;
        }

        #endregion

        #region Vòng lặp mô phỏng (Tick)

        public void Tick(float deltaTime) => Tick(deltaTime, deltaTime);

        /// <summary>
        /// <paramref name="deltaTime"/> là thời gian đã scale (dùng để mô phỏng);
        /// <paramref name="unscaledDeltaTime"/> là thời gian thực (dùng cho pha chậm dần,
        /// vì lúc đó Time.timeScale đang được tween về 0).
        /// </summary>
        public void Tick(float deltaTime, float unscaledDeltaTime)
        {
            // Pha chậm dần phải chốt thua được kể cả khi Time.timeScale đã về 0 (deltaTime == 0).
            if (UpdateDefeatSlowdown(unscaledDeltaTime)) return;
            if (deltaTime <= 0 || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime)) return;

            UpdateUndoAvailability();
            if (State.CurrentValue == PuzzleState.Failed) return;

            while (deltaTime > 0)
            {
                float step = Math.Min(deltaTime, SimulationStep);
                SimulateStep(step);
                deltaTime -= step;
            }
            ValidateInvariantsInDevelopmentBuild();
        }

        private void SimulateStep(float deltaTime)
        {
            // Pha chậm dần do BoardController tween Time.timeScale; ở đây chỉ mô phỏng bằng
            // deltaTime đã được scale sẵn nên mọi chuyển động chậm lại đồng bộ.
            _conveyor.SelectEmittingBoxForEachPath(_road, _boxes);
            _conveyor.CommitFinishedReceivingSlices(deltaTime, ReceiveDuration, _cubeFactory, _layout, _undo, box =>
            {
                _rules.CompleteBoxesThatAreReady(box, _boxes, _publisher);
                SliceCommitted?.Invoke(); 
            });
            _traffic.CalculateAllowedSliceTravel(_conveyor.Slices, _road, deltaTime * PathSpeed);
            _conveyor.MoveSlicesAlongPathOrBeginReceiving(_traffic, _road, _boxes, comboCount => SliceReceiving?.Invoke(comboCount));
            _conveyor.FinishSlicesEnteringPath(deltaTime, EmissionDuration, _road);
            _conveyor.StartNextSliceEmissionOnEachPath(deltaTime, PathSpeed, EmissionDuration, _road, _traffic, _sliceFactory, _undo, () => SliceEmitted?.Invoke());
            EvaluateWinOrLoss();
        }

        /// <summary>
        /// Đếm pha chậm dần bằng thời gian thực; trả về true khi vừa chốt thua trong lần gọi này.
        /// </summary>
        private bool UpdateDefeatSlowdown(float unscaledDeltaTime)
        {
            if (!_isLosing.Value) return false;
            if (DefeatSlowdownDuration > 0f)
            {
                if (unscaledDeltaTime > 0f)
                    _defeatSlowdownTimer = Mathf.Max(0f, _defeatSlowdownTimer - unscaledDeltaTime);
                if (_defeatSlowdownTimer > 0f) return false;
            }

            ChangePuzzleState(PuzzleState.Failed);
            ValidateInvariantsInDevelopmentBuild();
            return true;
        }

        /// <summary>Bắt đầu pha chậm dần để thua; không khởi động lại nếu đang chạy.</summary>
        private void BeginDefeatSlowdown()
        {
            if (_isLosing.Value) return;
            _isLosing.Value = true;
            _defeatSlowdownTimer = DefeatSlowdownDuration;
            // Khóa Undo ngay trong tick phát hiện thua, không đợi tick sau.
            _undo.CanUseUndo.Value = false;
        }

        private void CancelDefeatSlowdown()
        {
            if (!_isLosing.Value) return;
            _isLosing.Value = false;
            _defeatSlowdownTimer = 0f;
        }

        private void UpdateUndoAvailability()
        {
            // Không cho hoàn tác khi đang chậm dần để thua (và đương nhiên khi đã thua).
            _undo.CanUseUndo.Value = !_isLosing.Value && _undo.CanUndo(State.CurrentValue, _conveyor.Slices);
        }

        private void EvaluateWinOrLoss()
        {
            bool jammed = _rules.EvaluateWinOrLoss(_boxes, _conveyor.Slices, _road, State.CurrentValue, ChangePuzzleState);
            if (State.CurrentValue != PuzzleState.Playing)
            {
                CancelDefeatSlowdown();
                return;
            }
            if (jammed) BeginDefeatSlowdown();
            else CancelDefeatSlowdown();
        }

        private void ChangePuzzleState(PuzzleState state)
        {
            if (_state.Value == state) return;
            _state.Value = state;
            if (state != PuzzleState.Playing)
            {
                CancelDefeatSlowdown();
                _undo.InvalidateRecord();
            }
        }

        #endregion

        #region Hoàn tác (Undo)

        public bool CanUndo() => !_isLosing.Value && _undo.CanUndo(State.CurrentValue, _conveyor.Slices);

        public UniTask<bool> ExecuteUndoWithAnimationAsync(MapBuilder layout = null, CancellationToken cancellationToken = default)
        {
            var targetLayout = layout != null ? layout : _layout;
            return _undo.ExecuteUndoWithAnimationAsync(_road, _cubeFactory, targetLayout, () => EvaluateWinOrLoss(), State.CurrentValue, _conveyor.Slices, cancellationToken);
        }

        #endregion

        #region Kiểm tra tính toàn vẹn (Invariants) & Dọn dẹp

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        [System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        private void ValidateInvariantsInDevelopmentBuild() => ValidateInvariants();

        public void ValidateInvariants()
        {
            int conserved = CompletedUnits;
            for (int b = 0; b < _boxes.Length; b++)
            {
                var box = _boxes[b];
                int stored = 0, emitting = 0, receiving = 0;
                for (int c = 0; c < box.Count; c++) stored += box.Cubes[c].SliceCount;
                for (int s = 0; s < _conveyor.SliceCount; s++)
                {
                    var slice = _conveyor.Slices[s];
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
            for (int s = 0; s < _conveyor.SliceCount; s++)
            {
                var slice = _conveyor.Slices[s];
                if (slice.Location == SliceLocation.Inactive) continue;
                if (slice.Path == null || slice.Source == null ||
                    (slice.Location == SliceLocation.Receiving && slice.Target == null))
                    throw new InvalidOperationException("Active slice has no owner/path.");
                conserved++;
            }
            _road.ValidateInvariants(_boxes, _conveyor.Slices);
            if (conserved != TotalUnits) throw new InvalidOperationException("Slice conservation failed.");
        }

        public void Clear()
        {
            Generation++;
            _slotOccupiedSubscription?.Dispose();
            _slotOccupiedSubscription = null;
            SlotOccupied.Value = 0;
            _undo.Clear();
            _conveyor.Clear();
            _rules.Reset();
            _road.Reset();
            _traffic.Reset();
            foreach (var box in _boxes)
            {
                if (box == null) continue;
                box.ReleaseCubes();
                box.ResetState();
            }
            _boxes = Array.Empty<Box>();
            _layout = null;
            _emissionOrder = 0;
            _paths = Array.Empty<PathRuntime>();
            _isBound = false;
            _isLosing.Value = false;
            _defeatSlowdownTimer = 0f;
            ChangePuzzleState(PuzzleState.Playing);
        }

        #endregion
    }
}
