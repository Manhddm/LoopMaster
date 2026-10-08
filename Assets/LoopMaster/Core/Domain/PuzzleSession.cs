using System;
using LoopMaster.Core.Actor.Box;
using LoopMaster.Core.Actor.Cube;
using LoopMaster.Core.Actor.Path;
using LoopMaster.Core.Actor.Slice;
using LoopMaster.Core.Data;
using LoopMaster.Development.Scripts.Game.Command;
using VContainer;
using VitalRouter;

namespace LoopMaster.Core.Domain
{
    public enum PuzzleState { Empty, Playing, Won, Failed }
    public enum MoveResult { Accepted, NotPlaying, InvalidBox, Blocked, HiddenOrFixed, PathFull }

    /// <summary>Cubes stay in boxes; only slices travel. Buffers are allocated when loading.</summary>
    public sealed class PuzzleSession
    {
        public const float PathSpeed = 3f;
        public const float ReceiveDuration = 0.5f;
        public const float SliceSpacing = .15f;
        public const float EmissionDuration = .25f;
        private const float SimulationStep = SliceSpacing / PathSpeed * .5f;
        private const float DistanceTolerance = .00001f;
        private long _emissionOrder;
        private CubeRunTime[] _cubes = Array.Empty<CubeRunTime>();
        private SliceRuntime[] _slices = Array.Empty<SliceRuntime>();
        private BoxRuntime[] _boxes = Array.Empty<BoxRuntime>();
        private PathRuntime[] _paths = Array.Empty<PathRuntime>();
        private float[] _pathTravel = Array.Empty<float>();
        private float[] _leaderGap = Array.Empty<float>();
        private int[] _leaders = Array.Empty<int>();
        [Inject] private readonly ICommandPublisher _publisher;
        public ReadOnlySpan<CubeRunTime> Cubes => _cubes;
        public ReadOnlySpan<SliceRuntime> Slices => _slices;
        public ReadOnlySpan<BoxRuntime> Boxes => _boxes;
        public ReadOnlySpan<PathRuntime> Paths => _paths;
        public PuzzleState State { get; private set; }
        // Path occupancy and total/completed units are measured in slices.
        public int TotalUnits { get; private set; }
        public int CompletedUnits { get; private set; }
        public int CompletedBoxes { get; private set; }
        public bool HasUnsupportedRules { get; private set; }
        public bool IsPaused { get; set; }
        public event Action<PuzzleState> StateChanged;
        public event Action<int> BoxCompleted;

        public void Initialize(LevelGameData level, PathRuntime[] paths, BoxRoute[] routes)
        {
            if (level?.Boxes == null || level.Boxes.Count == 0 || paths == null || paths.Length == 0 ||
                routes == null || routes.Length != level.Boxes.Count)
                throw new ArgumentException("Session requires boxes, paths and a route for every box.");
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
                if (count > GetCapacity(data.BoxType)) throw new ArgumentException($"Box {i} exceeds its capacity.");
                for (int j = 0; j < count; j++)
                {
                    var cube = data.Cubes[j];
                    if (cube == null || cube.Type <= 0 || cube.Type == 100 || cube.Type == 200 || cube.Type >= 300)
                        throw new ArgumentException("Invalid cube type.");
                }
                totalCubes = checked(totalCubes + count);
                totalSlots = checked(totalSlots + GetCapacity(data.BoxType));
            }
            int totalSlices = checked(totalCubes * SliceRuntime.PerCube);
            // Partial cubes can split across boxes, but cannot exceed the available box slots.
            _cubes = new CubeRunTime[Math.Min(totalSlices, totalSlots)];
            _slices = new SliceRuntime[totalSlices];
            _pathTravel = new float[totalSlices];
            _leaderGap = new float[totalSlices];
            _leaders = new int[totalSlices];
            _boxes = new BoxRuntime[level.Boxes.Count];
            _paths = paths;
            int cursor = 0;
            bool unsupported = groupBlocked;
            for (int i = 0; i < _boxes.Length; i++)
            {
                var data = level.Boxes[i];
                var box = new BoxRuntime(i, data, GetCapacity(data.BoxType), routes[i], groupBlocked);
                _boxes[i] = box;
                unsupported |= box.HasUnsupportedRules;
                if (data.Cubes == null) continue;
                for (int j = 0; j < data.Cubes.Count; j++)
                {
                    var cube = new CubeRunTime(cursor, i, data.Cubes[j], 1);
                    cube.SlotIndex = box.Occupied;
                    _cubes[cursor] = cube;
                    box.CubeIds[box.Count++] = cursor++;
                    box.Occupied++;
                    box.StoredSlices += SliceRuntime.PerCube;
                    unsupported |= cube.IsSecret || cube.NumLock != 0 || cube.GroupKeyId != 0 || cube.Type > 200;
                }
            }
            for (int i = cursor; i < _cubes.Length; i++) _cubes[i] = new CubeRunTime(i);
            for (int i = 0; i < _slices.Length; i++) _slices[i] = new SliceRuntime(i);
            foreach (var path in paths)
            {
                path.Occupied = path.Reserved = 0;
                path.EmittingBoxId = -1;
            }
            _emissionOrder = 0;
            TotalUnits = _slices.Length;
            CompletedUnits = CompletedBoxes = 0;
            HasUnsupportedRules = unsupported;
            IsPaused = false;
            SetState(PuzzleState.Playing);
            for (int i = 0; i < _boxes.Length; i++) CheckCompletion(_boxes[i]);
            CheckOutcome();
        }

        public int GetSize(int type) => 1;
        private int GetCapacity(BoxType type) => type == BoxType.Long ? 6 : 4;

        public MoveResult TrySend(int boxId)
        {
            if (State != PuzzleState.Playing || IsPaused) return MoveResult.NotPlaying;
            if ((uint)boxId >= (uint)_boxes.Length) return MoveResult.InvalidBox;
            var source = _boxes[boxId];
            if (!source.CanSend) return MoveResult.Blocked;
            int groupSlices = GetExposedGroupSize(source, out int color);
            if (groupSlices == 0) return MoveResult.HiddenOrFixed;
            int destination = FindReceiver(source.PathId, source.PortDistance, color, source.Id, float.MaxValue);
            int amount = destination >= 0 ? Math.Min(groupSlices, _boxes[destination].AvailableSlices) : groupSlices;
            var path = _paths[source.PathId];
            if (amount > path.Available) return MoveResult.PathFull;
            // Reserve the whole batch; queued slices still belong to the source cube.
            source.PendingEmission = amount;
            source.EmissionOrder = ++_emissionOrder;
            source.EmissionCooldown = 0;
            path.Reserved += amount;
            return MoveResult.Accepted;
        }

        private int GetExposedGroupSize(BoxRuntime box, out int color)
        {
            color = 0;
            int total = 0;
            for (int i = box.Count - 1; i >= 0; i--)
            {
                var cube = _cubes[box.CubeIds[i]];
                if (cube.IsSecret || cube.IsFixed || cube.NumLock > 0 || cube.GroupKeyId != 0 || cube.Type > 200) break;
                if (color == 0) color = cube.ColorId;
                if (cube.ColorId != color) break;
                total += cube.SliceCount;
            }
            return total;
        }

        public void Tick(float deltaTime)
        {
            if (State != PuzzleState.Playing || IsPaused || deltaTime <= 0 || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime)) return;
            // Bound movement so a slow frame cannot skip an insertion gap or reorder arrivals.
            while (deltaTime > 0 && State == PuzzleState.Playing)
            {
                float step = Math.Min(deltaTime, SimulationStep);
                TickStep(step);
                deltaTime -= step;
            }
        }

        public void UnlockColorLock(int colorId)
        {
            if (colorId <= 0) return;
            for (int i = 0; i < _boxes.Length; i++)
            {
                var box = _boxes[i];
                if (box.LockColor == colorId)
                    box.LockColor = 0;
            }
            for (int i = 0; i < _boxes.Length; i++) 
                CheckCompletion(_boxes[i]);
        }

        private void TickStep(float deltaTime)
        {
            SelectEmissionGates();
            // Commit earlier arrivals before scheduling new reservations.
            for (int i = 0; i < _slices.Length; i++)
            {
                var slice = _slices[i];
                if (slice.Location != SliceLocation.Receiving) continue;
                slice.ReceiveTime += deltaTime;
                if (slice.ReceiveTime < ReceiveDuration) continue;
                var box = slice.BoxRuntime;
                box.ReservedSlices--;
                CubeRunTime cube = box.Count > 0 ? _cubes[box.CubeIds[box.Count - 1]] : null;
                if (cube == null || cube.SliceCount == SliceRuntime.PerCube)
                {
                    cube = RentCube(box.Id, slice.Type);
                    cube.SliceCount = 0;
                    box.CubeIds[box.Count++] = cube.Id;
                    box.Occupied++;
                }
                cube.SliceCount++;
                box.StoredSlices++;
                slice.Location = SliceLocation.Inactive;
                slice.IsMoved = false;
                slice.BoxRuntime = null;
                slice.PathId = -1;
                if (box.ReservedSlices == 0) box.ReservedColor = 0;
                RefreshSlots(box);
                CheckCompletion(box);
            }
            CalculatePathTravel(deltaTime * PathSpeed);
            for (int i = 0; i < _slices.Length; i++)
            {
                var slice = _slices[i];
                if (slice.Location != SliceLocation.OnPath) continue;
                var path = _paths[slice.PathId];
                float travel = _pathTravel[i];
                int receiver = FindReceiver(slice.PathId, slice.Distance, slice.ColorId,
                    slice.Travelled < path.Length ? slice.SourceBoxId : -1, travel);
                if (receiver >= 0) ScheduleReceive(slice, _boxes[receiver]);
                else
                {
                    if (slice.GatePassOrder != 0 && path.EmittingBoxId >= 0 &&
                        path.Wrap(_boxes[path.EmittingBoxId].PortDistance - slice.Distance) <= travel)
                        slice.GatePassOrder = 0;
                    slice.Distance = path.Wrap(slice.Distance + travel);
                    slice.Travelled += travel;
                }
            }
            AdvanceEmissions(deltaTime);
            StartEmissions(deltaTime);
            CheckOutcome();
        }

        private float LimitTravelAtGate(SliceRuntime slice, float travel)
        {
            var path = _paths[slice.PathId];
            if (path.EmittingBoxId < 0) return travel;
            var source = _boxes[path.EmittingBoxId];
            float toPort = path.Wrap(source.PortDistance - slice.Distance);
            // Slices already crossing when the gate closes must finish crossing.
            if (toPort <= DistanceTolerance || slice.GatePassOrder == source.EmissionOrder) return travel;
            return Math.Min(travel, Math.Max(0, toPort - SliceSpacing));
        }

        private void CalculatePathTravel(float travel)
        {
            int count = 0;
            for (int i = 0; i < _slices.Length; i++)
            {
                var slice = _slices[i];
                _leaders[i] = -1;
                if (slice.Location != SliceLocation.OnPath) { _pathTravel[i] = 0; continue; }
                count++;
                var path = _paths[slice.PathId];
                _pathTravel[i] = LimitTravelAtGate(slice, travel);
                float gap = path.Length;
                for (int j = 0; j < _slices.Length; j++)
                {
                    var leader = _slices[j];
                    if (j == i || leader.Location != SliceLocation.OnPath || leader.PathId != slice.PathId) continue;
                    float candidate = path.Wrap(leader.Distance - slice.Distance);
                    if (candidate <= DistanceTolerance && j > i) continue;
                    if (candidate >= gap) continue;
                    gap = candidate;
                    _leaders[i] = j;
                }
                _leaderGap[i] = Math.Max(0, gap - SliceSpacing);
            }
            // Propagate braking backwards through the queue, independent of slice IDs.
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

        private void AdvanceEmissions(float deltaTime)
        {
            for (int i = 0; i < _slices.Length; i++)
            {
                var slice = _slices[i];
                if (slice.Location != SliceLocation.Emitting) continue;
                slice.EmissionTime += deltaTime;
                if (slice.EmissionTime < EmissionDuration) continue;
                // Recheck the actual landing point; stopped traffic invalidates free-flow forecasts.
                if (!HasLandingGap(slice)) { slice.EmissionTime = EmissionDuration; continue; }
                var path = _paths[slice.PathId];
                var source = _boxes[slice.SourceBoxId];
                path.Reserved--;
                path.Occupied++;
                source.EmittingSlices--;
                slice.Location = SliceLocation.OnPath;
                // Land at the port; path movement starts on the next substep.
                slice.Travelled = 0;
                slice.Distance = path.Wrap(source.PortDistance);
                int receiver = FindReceiver(slice.PathId, slice.Distance, slice.ColorId, source.Id, 0);
                if (receiver >= 0) ScheduleReceive(slice, _boxes[receiver]);
            }
        }

        private void SelectEmissionGates()
        {
            for (int p = 0; p < _paths.Length; p++)
            {
                var path = _paths[p];
                if (path.EmittingBoxId >= 0 && !_boxes[path.EmittingBoxId].IsEmitting)
                    path.EmittingBoxId = -1;
                if (path.EmittingBoxId < 0)
                {
                    long order = long.MaxValue;
                    for (int b = 0; b < _boxes.Length; b++)
                    {
                        var box = _boxes[b];
                        if (box.PathId != p || box.PendingEmission == 0 || box.EmissionOrder >= order) continue;
                        path.EmittingBoxId = b;
                        order = box.EmissionOrder;
                    }
                    if (path.EmittingBoxId >= 0)
                    {
                        var source = _boxes[path.EmittingBoxId];
                        for (int i = 0; i < _slices.Length; i++)
                        {
                            var slice = _slices[i];
                            if (slice.Location != SliceLocation.OnPath || slice.PathId != p) continue;
                            float toPort = path.Wrap(source.PortDistance - slice.Distance);
                            if (toPort < SliceSpacing) slice.GatePassOrder = source.EmissionOrder;
                        }
                    }
                }
            }
        }

        private void StartEmissions(float deltaTime)
        {
            for (int p = 0; p < _paths.Length; p++)
            {
                var path = _paths[p];
                if (path.EmittingBoxId < 0) continue;
                var source = _boxes[path.EmittingBoxId];
                source.EmissionCooldown = Math.Max(0, source.EmissionCooldown - deltaTime);
                if (source.PendingEmission == 0 || source.EmissionCooldown > DistanceTolerance ||
                    !HasInsertionGap(source)) continue;
                LaunchSlice(source);
            }
        }

        private bool HasInsertionGap(BoxRuntime source)
        {
            var path = _paths[source.PathId];
            for (int i = 0; i < _slices.Length; i++)
            {
                var slice = _slices[i];
                if (slice.PathId != source.PathId) continue;
                float position;
                if (slice.Location == SliceLocation.OnPath)
                    position = slice.Distance + LimitTravelAtGate(slice, PathSpeed * EmissionDuration);
                else if (slice.Location == SliceLocation.Emitting)
                    position = slice.Distance + PathSpeed * slice.EmissionTime;
                else continue;
                // Predict spacing at landing, including slices already flying to the port.
                float gap = path.Wrap(position - source.PortDistance);
                if (Math.Min(gap, path.Length - gap) + DistanceTolerance < SliceSpacing) return false;
            }
            return true;
        }

        private bool HasLandingGap(SliceRuntime landing)
        {
            var path = _paths[landing.PathId];
            for (int i = 0; i < _slices.Length; i++)
            {
                var slice = _slices[i];
                if (slice.Location != SliceLocation.OnPath || slice.PathId != landing.PathId) continue;
                float gap = path.Wrap(slice.Distance - landing.Distance);
                if (Math.Min(gap, path.Length - gap) + DistanceTolerance < SliceSpacing) return false;
            }
            return true;
        }

        private void LaunchSlice(BoxRuntime source)
        {
            int free = 0;
            while (free < _slices.Length && _slices[free].Location != SliceLocation.Inactive) free++;
            if (free == _slices.Length) throw new InvalidOperationException("Slice buffer exhausted.");
            var cube = _cubes[source.CubeIds[source.Count - 1]];
            int slot = cube.SlotIndex * SliceRuntime.PerCube + cube.SliceCount - 1;
            _slices[free].BeginEmission(cube.Type, source.Id, source.PathId,
                _paths[source.PathId].Wrap(source.PortDistance), slot);
            source.PendingEmission--;
            source.EmittingSlices++;
            source.EmissionCooldown = SliceSpacing / PathSpeed;
            source.StoredSlices--;
            cube.SliceCount--;
            if (cube.SliceCount == 0)
            {
                source.Count--;
                source.Occupied--;
                cube.Location = CubeLocation.Inactive;
                cube.BoxId = -1;
            }
            RefreshSlots(source);
        }

        private int FindReceiver(int pathId, float from, int color, int excludedBox, float maxTravel)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            var path = _paths[pathId];
            for (int i = 0; i < _boxes.Length; i++)
            {
                var box = _boxes[i];
                if (i == excludedBox || box.PathId != pathId || !CanReceive(box, color)) continue;
                float distance = path.Wrap(box.PortDistance - from);
                // A slice at an eligible port can enter now; tiny positive distances must not skip a lap.
                if (distance > maxTravel || distance >= bestDistance) continue;
                best = i;
                bestDistance = distance;
            }
            return best;
        }

        private bool CanReceive(BoxRuntime box, int color)
        {
            if (!box.CanReceive) return false;
            if (box.Count > 0 && _cubes[box.CubeIds[box.Count - 1]].IsSecret) return false;
            int receivingColor = box.ReceiveColor(_cubes);
            return receivingColor == 0 || receivingColor == color;
        }

        private void ScheduleReceive(SliceRuntime slice, BoxRuntime target)
        {
            _paths[slice.PathId].Occupied--;
            slice.Location = SliceLocation.Receiving;
            slice.BoxRuntime = target;
            slice.SlotIndex = target.StoredSlices + target.ReservedSlices;
            slice.Distance = target.PortDistance;
            slice.ReceiveTime = 0;
            target.ReservedSlices++;
            target.ReservedColor = slice.ColorId;
        }

        private CubeRunTime RentCube(int boxId, int type)
        {
            for (int i = 0; i < _cubes.Length; i++)
                if (_cubes[i].Location == CubeLocation.Inactive)
                {
                    _cubes[i].Reset(boxId, type, 1);
                    return _cubes[i];
                }
            throw new InvalidOperationException("Cube buffer exhausted; slice conservation was violated.");
        }

        private void RefreshSlots(BoxRuntime box)
        {
            for (int i = 0; i < box.Count; i++) _cubes[box.CubeIds[i]].SlotIndex = i;
        }

        private void CheckCompletion(BoxRuntime box)
        {
            if (box.IsLocked || box.IsCompleted || box.HasUnsupportedRules || box.ReservedSlices > 0 ||
                box.StoredSlices != box.Capacity * SliceRuntime.PerCube || box.Count == 0) return;
            int color = _cubes[box.CubeIds[0]].ColorId;
            for (int i = 0; i < box.Count; i++)
            {
                var cube = _cubes[box.CubeIds[i]];
                if (cube.ColorId != color || cube.IsSecret || cube.NumLock > 0 || cube.GroupKeyId != 0 || cube.Type > 200) return;
            }
            box.IsCompleted = true;
            CompletedBoxes++;
            CompletedUnits += box.StoredSlices;
            for (int i = 0; i < box.Count; i++) _cubes[box.CubeIds[i]].Location = CubeLocation.Completed;
            _publisher.Publish(new DoneBoxCommand{BoxRuntime = box});
        }

        private void CheckOutcome()
        {
            if (CompletedUnits == TotalUnits) { SetState(PuzzleState.Won); return; }
            if (HasUnsupportedRules) return;
            for (int p = 0; p < _paths.Length; p++)
            {
                if (_paths[p].Occupied < _paths[p].Capacity || _paths[p].Reserved > 0) continue;
                bool canDrain = false;
                for (int i = 0; i < _slices.Length && !canDrain; i++)
                {
                    var slice = _slices[i];
                    if (slice.Location == SliceLocation.Receiving) { canDrain = true; break; }
                    if (slice.Location != SliceLocation.OnPath || slice.PathId != p) continue;
                    for (int b = 0; b < _boxes.Length; b++)
                        if (_boxes[b].PathId == p && CanReceive(_boxes[b], slice.ColorId)) { canDrain = true; break; }
                }
                for (int b = 0; b < _boxes.Length && !canDrain; b++)
                {
                    var box = _boxes[b];
                    if (!box.CanSend) continue;
                    int amount = GetExposedGroupSize(box, out int color);
                    int receiver = FindReceiver(box.PathId, box.PortDistance, color, box.Id, float.MaxValue);
                    if (receiver >= 0) amount = Math.Min(amount, _boxes[receiver].AvailableSlices);
                    if (amount > 0 && amount <= _paths[box.PathId].Available) canDrain = true;
                }
                if (!canDrain) { SetState(PuzzleState.Failed); return; }
            }
        }

        private void SetState(PuzzleState state)
        {
            if (State == state) return;
            State = state;
            StateChanged?.Invoke(state);
        }

        public void Clear()
        {
            foreach (var path in _paths)
            {
                path.Occupied = path.Reserved = 0;
                path.EmittingBoxId = -1;
            }
            _boxes = Array.Empty<BoxRuntime>();
            _cubes = Array.Empty<CubeRunTime>();
            _slices = Array.Empty<SliceRuntime>();
            _paths = Array.Empty<PathRuntime>();
            _pathTravel = Array.Empty<float>();
            _leaderGap = Array.Empty<float>();
            _leaders = Array.Empty<int>();
            TotalUnits = CompletedUnits = CompletedBoxes = 0;
            HasUnsupportedRules = IsPaused = false;
            SetState(PuzzleState.Empty);
        }
    }
}
