using System;
using LoopMaster.Core.Actor.Box;
using LoopMaster.Core.Actor.Cube;
using LoopMaster.Core.Actor.Path;
using LoopMaster.Core.Domain;
using LoopMaster.Development.Scripts.Game.Factory.Cube;
using LoopMaster.Development.Scripts.Input;
using R3;
using UnityEngine;
using VContainer.Unity;

namespace LoopMaster.Development.Scripts.Game.Map
{
    public sealed class BoardController : IStartable, ITickable, IDisposable
    {
        private readonly MapBuilder _mapBuilder;
        private readonly Camera _camera;
        private readonly ITouch _touch;
        private readonly ICubeFactory _cubeFactory;
        private readonly PuzzleSession _session;
        private IDisposable _touchSubscription;
        private Cube[] _views = Array.Empty<Cube>();
        private CubeLocation[] _locations = Array.Empty<CubeLocation>();
        private int[] _boxIds = Array.Empty<int>();
        public PuzzleSession Session => _session;
        public event Action<MoveResult> MoveRejected;

        public BoardController(MapBuilder mapBuilder, ITouch touch, Camera camera,
            ICubeFactory cubeFactory, PuzzleSession session)
        {
            _mapBuilder = mapBuilder;
            _touch = touch;
            _camera = camera;
            _cubeFactory = cubeFactory;
            _session = session;
        }

        public void Start()
        {
            _touch.IsActive = false;
            _touchSubscription = _touch.OnTouch.Subscribe(HandleInput);
            _mapBuilder.Built += BindMap;
            _mapBuilder.Cleared += ClearBindings;
            if (_mapBuilder.LevelData != null) BindMap();
        }

        private void BindMap()
        {
            var data = _mapBuilder.LevelData;
            int count = _mapBuilder.Paths.Count;
            if (count == 0 || data.PathLength < 1)
                throw new InvalidOperationException("Gameplay requires a path and positive level.l capacity.");
            var paths = new PathRuntime[count];
            for (int i = 0; i < count; i++)
                paths[i] = new PathRuntime(_mapBuilder.Paths[i], data.Paths[i].IsCircle == 1, data.PathLength);
            var routes = new BoxRoute[_mapBuilder.Boxes.Count];
            for (int i = 0; i < routes.Length; i++)
            {
                // i/iv2 are legacy path-point indices, not path IDs. Until decoded, project the box port.
                Vector3 port = data.Boxes[i].Position + Quaternion.Euler(data.Boxes[i].Rotation) * Vector3.forward * 1.75f;
                float closest = float.MaxValue, distance = 0;
                int pathId = 0;
                for (int p = 0; p < paths.Length; p++)
                {
                    float candidate = paths[p].Project(port, out float squaredDistance);
                    if (squaredDistance >= closest) continue;
                    closest = squaredDistance;
                    pathId = p;
                    distance = candidate;
                }
                routes[i] = new BoxRoute(pathId, distance);
            }
            _session.Initialize(data, paths, routes);
            _views = new Cube[_session.Cubes.Length];
            _locations = new CubeLocation[_views.Length];
            _boxIds = new int[_views.Length];
            int originalCount = _mapBuilder.Cubes.Count;
            _cubeFactory.Prewarm(_views.Length - originalCount);
            for (int i = 0; i < _views.Length; i++)
            {
                _views[i] = i < originalCount ? _mapBuilder.Cubes[i] : _mapBuilder.CreateFragmentView(_session.Cubes[0].Type);
                _locations[i] = (CubeLocation)(-1);
                _boxIds[i] = -2;
                if (_session.Cubes[i].Location != CubeLocation.Inactive)
                    _cubeFactory.Configure(_views[i], _session.Cubes[i]);
            }
            for (int i = 0; i < _mapBuilder.Boxes.Count; i++)
            {
                _mapBuilder.Boxes[i].Bind(_session.Boxes[i]);
                if (_mapBuilder.Boxes[i].Cubes.Capacity < _session.Boxes[i].Capacity)
                    _mapBuilder.Boxes[i].Cubes.Capacity = _session.Boxes[i].Capacity;
            }
            SyncViews();
            _touch.IsActive = _session.State == PuzzleState.Playing;
            if (_session.HasUnsupportedRules)
                Debug.LogWarning("Core gameplay loaded: unresolved locks/secret/single/surprise/cover rules remain blocked. Failure detection is disabled for this level.");
        }

        public void Tick()
        {
            if (_views.Length == 0) return;
            _session.Tick(Time.deltaTime);
            SyncViews();
            _touch.IsActive = _session.State == PuzzleState.Playing && !_session.IsPaused;
        }

        public MoveResult TrySend(int boxId)
        {
            var result = _session.TrySend(boxId);
            if (result == MoveResult.Accepted) SyncViews();
            else MoveRejected?.Invoke(result);
            return result;
        }

        private void HandleInput(Vector2 position)
        {
            if (_camera == null || !Physics.Raycast(_camera.ScreenPointToRay(position), out var hit)) return;
            var cube = hit.collider.GetComponentInParent<Cube>();
            if (cube != null)
            {
                var runtime = cube.CubeRunTime;
                if (runtime == null || runtime.Location != CubeLocation.InBox || cube.Box == null) return;
                var box = cube.Box.Runtime;
                // A tap on a covered color must not select a color deeper in the stack.
                for (int i = box.Count - 1; i >= 0; i--)
                {
                    var exposed = _session.Cubes[box.GetCubeId(i)];
                    if (exposed.ColorId != runtime.ColorId || exposed.IsSecret || exposed.IsFixed) return;
                    if (exposed.Id == runtime.Id) { TrySend(box.Id); return; }
                }
                return;
            }
            var boxView = hit.collider.GetComponentInParent<Box>();
            if (boxView?.Runtime != null) TrySend(boxView.Runtime.Id);
        }

        private void SyncViews()
        {
            for (int i = 0; i < _mapBuilder.Boxes.Count; i++) _mapBuilder.Boxes[i].Cubes.Clear();
            for (int i = 0; i < _views.Length; i++)
            {
                var cube = _session.Cubes[i];
                var view = _views[i];
                if (cube.Location == CubeLocation.Inactive) continue;
                bool changed = _locations[i] != cube.Location || _boxIds[i] != cube.BoxId;
                if (changed)
                {
                    if (view.CubeRunTime == null) _cubeFactory.Configure(view, cube);
                    view.gameObject.SetActive(true);
                    bool inBox = cube.Location == CubeLocation.InBox || cube.Location == CubeLocation.Completed;
                    view.Box = cube.BoxId >= 0 ? _mapBuilder.Boxes[cube.BoxId] : null;
                    var parent = inBox ? (view.Box.CubeParent != null ? view.Box.CubeParent : view.Box.transform) : _mapBuilder.GeneratedRoot;
                    view.CachedTransform.SetParent(parent, false);
                    _locations[i] = cube.Location;
                    _boxIds[i] = cube.BoxId;
                }
                view.SetSize(cube.Size);
                if (cube.Location == CubeLocation.InBox || cube.Location == CubeLocation.Completed)
                {
                    view.CachedTransform.SetPositionAndRotation(
                        _mapBuilder.GetCubeWorldPosition(view.Box, cube.SlotIndex, cube.Size), view.Box.transform.rotation);
                    view.Box.Cubes.Add(view);
                    view.IsSecret.Value = cube.IsSecret;
                    continue;
                }
                var path = _session.Paths[cube.PathId];
                Vector3 position = path.GetPosition(cube.Distance) + Vector3.up;
                if (cube.Location == CubeLocation.Receiving)
                {
                    Vector3 target = _mapBuilder.GeneratedRoot.InverseTransformPoint(
                        _mapBuilder.GetCubeWorldPosition(_mapBuilder.Boxes[cube.BoxId], cube.SlotIndex, cube.Size));
                    float t = Mathf.Clamp01(cube.ReceiveTime / PuzzleSession.ReceiveDuration);
                    position = Vector3.Lerp(position, target, t * t * (3 - 2 * t));
                }
                Vector3 tangent = path.GetPosition(cube.Distance + .05f) - path.GetPosition(cube.Distance - .05f);
                tangent.y = 0;
                Quaternion rotation = tangent.sqrMagnitude > .00001f ? Quaternion.LookRotation(tangent, Vector3.up) : Quaternion.identity;
                view.CachedTransform.SetLocalPositionAndRotation(position, rotation);
            }
        }

        private void ClearBindings()
        {
            _touch.IsActive = false;
            _views = Array.Empty<Cube>();
            _locations = Array.Empty<CubeLocation>();
            _boxIds = Array.Empty<int>();
            _session.Clear();
        }

        public void Dispose()
        {
            _touchSubscription?.Dispose();
            _mapBuilder.Built -= BindMap;
            _mapBuilder.Cleared -= ClearBindings;
            ClearBindings();
        }
    }
}
