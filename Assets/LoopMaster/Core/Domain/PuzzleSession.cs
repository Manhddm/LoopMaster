using System;
using LoopMaster.Core.Actor.Box;
using LoopMaster.Core.Actor.Cube;
using LoopMaster.Core.Actor.Path;
using LoopMaster.Core.Data;

namespace LoopMaster.Core.Domain
{
    public enum PuzzleState { Empty, Playing, Won, Failed }
    public enum MoveResult { Accepted, NotPlaying, InvalidBox, Blocked, HiddenOrFixed, PathFull }

    /// <summary>Owns gameplay state. Buffers and fragment objects are allocated only when loading.</summary>
    public sealed class PuzzleSession
    {
        public const float PathSpeed = 3f;
        public const float ReceiveDuration = 1f;
        private const int NormalBoxCapacity = 4;
        private const int LongBoxCapacity = 6;
        private CubeRunTime[] _cubes = Array.Empty<CubeRunTime>();
        private BoxRuntime[] _boxes = Array.Empty<BoxRuntime>();
        private PathRuntime[] _paths = Array.Empty<PathRuntime>();
        public ReadOnlySpan<CubeRunTime> Cubes => _cubes;
        public ReadOnlySpan<BoxRuntime> Boxes => _boxes;
        public ReadOnlySpan<PathRuntime> Paths => _paths;
        public PuzzleState State { get; private set; }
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
            int total = 0;
            for (int i = 0; i < level.Boxes.Count; i++)
            {
                var data = level.Boxes[i];
                if (data == null || (uint)data.BoxType > (uint)BoxType.Long || routes[i].PathId < 0 || routes[i].PathId >= paths.Length ||
                    paths[routes[i].PathId] == null || float.IsNaN(routes[i].Distance) || float.IsInfinity(routes[i].Distance))
                    throw new ArgumentException("Invalid box route or data.");
                int occupied = 0;
                if (data.Cubes != null)
                    for (int j = 0; j < data.Cubes.Count; j++)
                    {
                        var cube = data.Cubes[j];
                        if (cube == null || cube.Type <= 0 || cube.Type == 100 || cube.Type == 200 || cube.Type >= 300)
                            throw new ArgumentException("Invalid cube type.");
                        occupied = checked(occupied + GetSize(cube.Type));
                    }
                if (occupied > GetCapacity(data.BoxType))
                    throw new ArgumentException($"Box {i} exceeds its capacity.");
                total = checked(total + occupied);
            }

            // Each fragment has at least one unit: total units bound the maximum live fragment count.
            var cubes = new CubeRunTime[total];
            var boxes = new BoxRuntime[level.Boxes.Count];
            int cursor = 0;
            bool unsupported = groupBlocked;
            for (int i = 0; i < boxes.Length; i++)
            {
                var data = level.Boxes[i];
                var box = new BoxRuntime(i, data, GetCapacity(data.BoxType), routes[i], groupBlocked);
                boxes[i] = box;
                unsupported |= box.HasUnsupportedRules;
                if (data.Cubes == null) continue;
                for (int j = 0; j < data.Cubes.Count; j++)
                {
                    var cube = new CubeRunTime(cursor, i, data.Cubes[j], GetSize(data.Cubes[j].Type));
                    cube.SlotIndex = box.Occupied;
                    cubes[cursor] = cube;
                    box.CubeIds[box.Count++] = cursor++;
                    box.Occupied += cube.Size;
                    unsupported |= cube.IsSecret || cube.NumLock != 0 || cube.GroupKeyId != 0 || cube.Type > 200;
                }
            }
            for (int i = cursor; i < total; i++) cubes[i] = new CubeRunTime(i);
            _cubes = cubes;
            _boxes = boxes;
            _paths = paths;
            foreach (var path in paths) path.Occupied = 0;
            TotalUnits = total;
            CompletedUnits = CompletedBoxes = 0;
            HasUnsupportedRules = unsupported;
            IsPaused = false;
            SetState(PuzzleState.Playing);
            for (int i = 0; i < boxes.Length; i++) CheckCompletion(boxes[i]);
            CheckOutcome();
        }

        public int GetSize(int type) => 1;
        private int GetCapacity(BoxType type) => type == BoxType.Long ? LongBoxCapacity : NormalBoxCapacity;

        public MoveResult TrySend(int boxId)
        {
            if (State != PuzzleState.Playing || IsPaused) return MoveResult.NotPlaying;
            if ((uint)boxId >= (uint)_boxes.Length) return MoveResult.InvalidBox;
            var source = _boxes[boxId];
            if (!source.CanSend) return MoveResult.Blocked;
            int groupSize = GetExposedGroupSize(source, out int color);
            if (groupSize == 0) return MoveResult.HiddenOrFixed;

            // Deterministic initial policy: the nearest compatible port in the forward direction.
            int destination = FindReceiver(source.PathId, source.PortDistance, color, source.Id, float.MaxValue);
            int amount = destination >= 0 ? Math.Min(groupSize, _boxes[destination].Available) : groupSize;
            var path = _paths[source.PathId];
            if (amount > path.Available) return MoveResult.PathFull;
            int remaining = amount;
            float distance = path.Wrap(source.PortDistance);
            while (remaining > 0)
            {
                var cube = _cubes[source.CubeIds[source.Count - 1]];
                int take = Math.Min(cube.Size, remaining);
                CubeRunTime moving;
                if (take == cube.Size)
                {
                    source.Count--;
                    moving = cube;
                }
                else
                {
                    moving = RentFragment(source.Id, cube.Type, take);
                    cube.Size -= take;
                }
                source.Occupied -= take;
                moving.Location = CubeLocation.OnPath;
                moving.SourceBoxId = source.Id;
                moving.BoxId = -1;
                moving.PathId = source.PathId;
                moving.Travelled = 0;
                // Keep emitted fragments separated while preserving their exposed-stack order.
                moving.Distance = path.Wrap(distance - (amount - remaining) * .35f);
                path.Occupied += take;
                remaining -= take;
            }
            RefreshSlots(source);
            CheckOutcome();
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
                total += cube.Size;
            }
            return total;
        }

        public void Tick(float deltaTime)
        {
            if (State != PuzzleState.Playing || IsPaused || deltaTime <= 0 || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime)) return;
            // Complete previous reservations before scheduling new arrivals.
            for (int i = 0; i < _cubes.Length; i++)
            {
                var cube = _cubes[i];
                if (cube.Location != CubeLocation.Receiving) continue;
                cube.ReceiveTime += deltaTime;
                if (cube.ReceiveTime < ReceiveDuration) continue;
                var box = _boxes[cube.BoxId];
                box.Reserved -= cube.Size;
                box.CubeIds[box.Count++] = cube.Id;
                box.Occupied += cube.Size;
                cube.Location = CubeLocation.InBox;
                cube.PathId = -1;
                if (box.Reserved == 0) box.ReservedColor = 0;
                RefreshSlots(box);
                CheckCompletion(box);
            }
            for (int i = 0; i < _cubes.Length; i++)
            {
                var cube = _cubes[i];
                if (cube.Location != CubeLocation.OnPath) continue;
                var path = _paths[cube.PathId];
                float travel = deltaTime * PathSpeed;
                // All ports crossed by this tick are considered, including wrap and large dt.
                int receiver = FindReceiver(cube.PathId, cube.Distance, cube.ColorId,
                    cube.Travelled < path.Length ? cube.SourceBoxId : -1, travel);
                if (receiver >= 0)
                {
                    var target = _boxes[receiver];
                    int amount = Math.Min(cube.Size, target.Available);
                    ScheduleReceive(cube, target, amount);
                }
                if (cube.Location == CubeLocation.OnPath)
                {
                    cube.Distance = path.Wrap(cube.Distance + travel);
                    cube.Travelled += travel;
                }
            }
            CheckOutcome();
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
                // A fragment at a port must make a full lap before visiting the same port again.
                if (distance < .0001f) distance = path.Length;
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

        private void ScheduleReceive(CubeRunTime cube, BoxRuntime target, int amount)
        {
            var incoming = cube;
            if (amount < cube.Size)
            {
                incoming = RentFragment(cube.SourceBoxId, cube.Type, amount);
                incoming.PathId = cube.PathId;
                cube.Size -= amount;
            }
            // Release path occupancy NOW; receiver reservations prevent concurrent overfill.
            _paths[incoming.PathId].Occupied -= amount;
            incoming.Location = CubeLocation.Receiving;
            incoming.BoxId = target.Id;
            incoming.SlotIndex = target.Occupied + target.Reserved;
            incoming.Distance = target.PortDistance;
            incoming.ReceiveTime = 0;
            target.Reserved += amount;
            target.ReservedColor = incoming.ColorId;
        }

        private CubeRunTime RentFragment(int boxId, int type, int size)
        {
            for (int i = 0; i < _cubes.Length; i++)
                if (_cubes[i].Location == CubeLocation.Inactive)
                {
                    _cubes[i].Reset(boxId, type, size);
                    return _cubes[i];
                }
            throw new InvalidOperationException("Fragment buffer exhausted; unit conservation was violated.");
        }

        private void RefreshSlots(BoxRuntime box)
        {
            int slot = 0;
            for (int i = 0; i < box.Count; i++)
            {
                var cube = _cubes[box.CubeIds[i]];
                cube.SlotIndex = slot;
                slot += cube.Size;
            }
        }

        private void CheckCompletion(BoxRuntime box)
        {
            if (box.IsCompleted || box.HasUnsupportedRules || box.Reserved > 0 || box.Occupied != box.Capacity || box.Count == 0) return;
            int color = _cubes[box.CubeIds[0]].ColorId;
            for (int i = 0; i < box.Count; i++)
            {
                var cube = _cubes[box.CubeIds[i]];
                if (cube.ColorId != color || cube.IsSecret || cube.NumLock > 0 || cube.GroupKeyId != 0 || cube.Type > 200) return;
            }
            box.IsCompleted = true;
            CompletedBoxes++;
            CompletedUnits += box.Occupied;
            for (int i = 0; i < box.Count; i++) _cubes[box.CubeIds[i]].Location = CubeLocation.Completed;
            BoxCompleted?.Invoke(box.Id);
        }

        private void CheckOutcome()
        {
            if (CompletedUnits == TotalUnits) { SetState(PuzzleState.Won); return; }
            if (HasUnsupportedRules) return;
            for (int p = 0; p < _paths.Length; p++)
            {
                var path = _paths[p];
                if (path.Occupied < path.Capacity) continue;
                bool canDrain = false;
                for (int i = 0; i < _cubes.Length && !canDrain; i++)
                {
                    var cube = _cubes[i];
                    if (cube.Location == CubeLocation.Receiving) { canDrain = true; break; }
                    if (cube.Location != CubeLocation.OnPath || cube.PathId != p) continue;
                    for (int b = 0; b < _boxes.Length; b++)
                        if (_boxes[b].PathId == p && CanReceive(_boxes[b], cube.ColorId)) { canDrain = true; break; }
                }
                if (canDrain) continue;
                // A move on another path may change a box; do not fail while a useful send exists.
                for (int b = 0; b < _boxes.Length && !canDrain; b++)
                {
                    var box = _boxes[b];
                    if (!box.CanSend) continue;
                    int amount = GetExposedGroupSize(box, out int color);
                    int receiver = FindReceiver(box.PathId, box.PortDistance, color, box.Id, float.MaxValue);
                    if (receiver >= 0) amount = Math.Min(amount, _boxes[receiver].Available);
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
            _boxes = Array.Empty<BoxRuntime>();
            _cubes = Array.Empty<CubeRunTime>();
            _paths = Array.Empty<PathRuntime>();
            TotalUnits = CompletedUnits = CompletedBoxes = 0;
            HasUnsupportedRules = IsPaused = false;
            SetState(PuzzleState.Empty);
        }
    }
}
