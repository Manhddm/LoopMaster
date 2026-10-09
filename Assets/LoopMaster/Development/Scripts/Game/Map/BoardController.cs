using System;
using LoopMaster.Core.Actor.Box;
using LoopMaster.Core.Actor.Path;
using LoopMaster.Core.Domain;
using LoopMaster.Development.Scripts.Game.Command;
using LoopMaster.Development.Scripts.Game.Cubes;
using LoopMaster.Development.Scripts.Game.Factory.Cube;
using LoopMaster.Development.Scripts.Input;
using R3;
using UnityEngine;
using VContainer.Unity;
using VitalRouter;

namespace LoopMaster.Development.Scripts.Game.Map
{
    [Routes]
    public partial class BoardController : IStartable, ITickable, IDisposable
    {
        private readonly MapBuilder _mapBuilder;
        private readonly Camera _camera;
        private readonly ITouch _touch;
        private readonly ICubeFinishFactory _cubeFinishFactory;
        private readonly PuzzleSession _session;
        private IDisposable _touchSubscription;
        public PuzzleSession Session => _session;
        public event Action<MoveResult> MoveRejected;

        public BoardController(MapBuilder mapBuilder, ITouch touch, Camera camera,
            PuzzleSession session, ICubeFinishFactory cubeFinishFactory)
        {
            _mapBuilder = mapBuilder;
            _touch = touch;
            _camera = camera;
            _session = session;
            _cubeFinishFactory = cubeFinishFactory;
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
                paths[i] = new PathRuntime(_mapBuilder.Paths[i], checked(data.PathLength * Slice.PerCube));
            var routes = new BoxRoute[_mapBuilder.Boxes.Count];
            for (int i = 0; i < routes.Length; i++)
            {
                // Preserve the current port projection until legacy point indices are decoded.
                Vector3 port = data.Boxes[i].Position +
                    Quaternion.Euler(data.Boxes[i].Rotation) * Vector3.forward * 1.75f;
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

            _cubeFinishFactory.Prewarm(_mapBuilder.Boxes.Count);
            // Session becomes the lifecycle owner before completion callbacks can return cubes.
            try
            {
                _session.Initialize(data, paths, routes, _mapBuilder.Boxes, _mapBuilder);
            }
            finally
            {
                if (_session.Boxes.Length > 0) _mapBuilder.TransferCubeOwnershipToSession();
            }
            RefreshInputState();
            if (_session.HasUnsupportedRules)
                Debug.LogWarning("Core gameplay loaded: unresolved locks/secret/single/surprise/cover rules remain blocked. Failure detection is disabled for this level.");
        }

        public void Tick()
        {
            _session.Tick(Time.deltaTime);
            // This only evaluates moving actor poses. No state copies, ID mapping or list rebuilding.
            foreach (var slice in _session.Slices) slice.UpdatePose(_mapBuilder);
            RefreshInputState();
        }

        private void RefreshInputState() =>
            _touch.IsActive = _session.State == PuzzleState.Playing && !_session.IsPaused;

        public MoveResult TrySend(int boxId)
        {
            var result = _session.TrySend(boxId);
            if (result != MoveResult.Accepted) MoveRejected?.Invoke(result);
            return result;
        }

        private void TrySend(Boxs.Box box)
        {
            var result = _session.TrySend(box);
            if (result != MoveResult.Accepted) MoveRejected?.Invoke(result);
        }

        private void HandleInput(Vector2 position)
        {
            if (_camera == null || !Physics.Raycast(_camera.ScreenPointToRay(position), out var hit)) return;
            var cube = hit.collider.GetComponentInParent<Cube>();
            if (cube != null)
            {
                var box = cube.Box;
                if (box == null) return;
                for (int i = box.Count - 1; i >= 0; i--)
                {
                    var exposed = box.Cubes[i];
                    if (exposed.ColorId != cube.ColorId || exposed.IsSecret.Value || exposed.IsFixed) return;
                    if (exposed == cube) { TrySend(box); return; }
                }
                return;
            }
            var boxView = hit.collider.GetComponentInParent<Boxs.Box>();
            if (boxView != null && boxView.Path != null) TrySend(boxView);
        }

        private void ClearBindings()
        {
            _touch.IsActive = false;
            _session.Clear();
        }

        [Route]
        private void OnCommand(DoneBoxCommand command)
        {
            var box = command.Box;
            int doneColor = box.CompletedColor;
            _session.UnlockColorLock(doneColor);
            foreach (var boxLock in _mapBuilder.BoxLocks)
                if (boxLock != null && boxLock.ColorId == doneColor) boxLock.UnlockBox().Forget();
            var finish = _cubeFinishFactory.Create(box.transform.position, box.transform.eulerAngles, doneColor);
            finish.PlayAnimation();
            finish.ActiveSprite(true);
        }

        public void Dispose()
        {
            UnmapRoutes();
            _touchSubscription?.Dispose();
            _mapBuilder.Built -= BindMap;
            _mapBuilder.Cleared -= ClearBindings;
            ClearBindings();
        }
    }
}
