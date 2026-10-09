using System;
using LoopMaster.Core.Actor.Box;
using LoopMaster.Core.Actor.Cube;
using LoopMaster.Core.Actor.Path;
using LoopMaster.Core.Actor.Slice;
using LoopMaster.Core.Domain;
using LoopMaster.Development.Scripts.Game.Command;
using LoopMaster.Development.Scripts.Game.Cubes;
using LoopMaster.Development.Scripts.Game.Factory.Cube;
using LoopMaster.Development.Scripts.Game.Factory.Slice;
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
        private const int UnassignedBoxId = -2;
        private const float MinPathDirectionSqrMagnitude = .00001f;

        private readonly MapBuilder _mapBuilder;
        private readonly Camera _camera;
        private readonly ITouch _touch;
        private readonly ICubeFactory _cubeFactory;
        private readonly ISliceFactory _sliceFactory;
        private readonly ICubeFinishFactory _cubeFinishFactory;
        private readonly PuzzleSession _session;
        private IDisposable _touchSubscription;
        private Cube[] _cubeViews = Array.Empty<Cube>();
        private Slice[] _sliceViews = Array.Empty<Slice>();
        private int[] _cubeViewBoxIds = Array.Empty<int>();
        public PuzzleSession Session => _session;
        public event Action<MoveResult> MoveRejected;

        public BoardController(MapBuilder mapBuilder, ITouch touch, Camera camera,
            ICubeFactory cubeFactory, ISliceFactory sliceFactory, PuzzleSession session,
            ICubeFinishFactory cubeFinishFactory)
        {
            _mapBuilder = mapBuilder;
            _touch = touch;
            _camera = camera;
            _cubeFactory = cubeFactory;
            _sliceFactory = sliceFactory;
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
                // Preserve the previous cube capacity; occupancy now counts individual slices.
                paths[i] = new PathRuntime(_mapBuilder.Paths[i],
                    checked(data.PathLength * SliceRuntime.PerCube));
            var routes = new BoxRoute[_mapBuilder.Boxes.Count];
            for (int i = 0; i < routes.Length; i++)
            {
                // i/iv2 are legacy point indices. Until decoded, project the box port.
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

            _session.Initialize(data, paths, routes);
            _cubeViews = new Cube[_session.Cubes.Length];
            _sliceViews = new Slice[_session.Slices.Length];
            _cubeViewBoxIds = new int[_cubeViews.Length];
            int originalCount = _mapBuilder.Cubes.Count;
            _cubeFinishFactory.Prewarm(_session.Boxes.Length);
            _cubeFactory.Prewarm(_cubeViews.Length - originalCount);
            _sliceFactory.Prewarm(_sliceViews.Length);
            for (int i = 0; i < _cubeViews.Length; i++)
            {
                _cubeViewBoxIds[i] = UnassignedBoxId;
                if (i >= originalCount) continue;
                _cubeViews[i] = _mapBuilder.Cubes[i];
                _cubeFactory.Configure(_cubeViews[i], _session.Cubes[i]);
            }

            for (int i = 0; i < _mapBuilder.Boxes.Count; i++)
            {
                var box = _mapBuilder.Boxes[i];
                box.Bind(_session.Boxes[i]);
                if (box.Cubes.Capacity < box.Runtime.Capacity) box.Cubes.Capacity = box.Runtime.Capacity;
            }

            SyncViews();
            _touch.IsActive = _session.State == PuzzleState.Playing;
            if (_session.HasUnsupportedRules)
                Debug.LogWarning(
                    "Core gameplay loaded: unresolved locks/secret/single/surprise/cover rules remain blocked. Failure detection is disabled for this level.");
        }

        public void Tick()
        {
            if (_sliceViews.Length == 0) return;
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
                for (int i = box.Count - 1; i >= 0; i--)
                {
                    var exposed = _session.Cubes[box.GetCubeId(i)];
                    if (exposed.ColorId != runtime.ColorId || exposed.IsSecret || exposed.IsFixed) return;
                    if (exposed.Id == runtime.Id)
                    {
                        TrySend(box.Id);
                        return;
                    }
                }

                return;
            }

            var boxView = hit.collider.GetComponentInParent<Boxs.Box>();
            if (boxView?.Runtime != null) TrySend(boxView.Runtime.Id);
        }

        private void SyncViews()
        {
            // Thu hồi trước để pool có thể tái sử dụng view ngay trong lần cập nhật này.
            ReleaseInactiveCubeViews();
            ReleaseInactiveSliceViews();
            SyncCubeViews();
            SyncSliceViews();
        }

        private void ReleaseInactiveCubeViews()
        {
            for (int i = 0; i < _cubeViews.Length; i++)
            {
                if (_session.Cubes[i].Location != CubeLocation.Inactive || _cubeViews[i] == null)
                    continue;

                _mapBuilder.ReleaseCubeView(_cubeViews[i]);
                _cubeViews[i] = null;
                _cubeViewBoxIds[i] = UnassignedBoxId;
            }
        }

        private void ReleaseInactiveSliceViews()
        {
            for (int i = 0; i < _sliceViews.Length; i++)
            {
                if (_session.Slices[i].Location != SliceLocation.Inactive || _sliceViews[i] == null)
                    continue;

                ReturnSlice(_sliceViews[i]);
                _sliceViews[i] = null;
            }
        }

        private void SyncCubeViews()
        {
            // Danh sách trong mỗi box được dựng lại từ trạng thái hiện tại của model.
            for (int i = 0; i < _mapBuilder.Boxes.Count; i++)
                _mapBuilder.Boxes[i].Cubes.Clear();

            for (int i = 0; i < _cubeViews.Length; i++)
            {
                var cubeRuntime = _session.Cubes[i];
                if (cubeRuntime.Location == CubeLocation.Inactive)
                    continue;

                var cubeView = _cubeViews[i];
                if (cubeView == null)
                {
                    cubeView = _mapBuilder.CreateCubeView(cubeRuntime);
                    _cubeViews[i] = cubeView;
                }

                var boxView = _mapBuilder.Boxes[cubeRuntime.BoxId];
                if (_cubeViewBoxIds[i] != cubeRuntime.BoxId)
                {
                    cubeView.Box = boxView;
                    Transform cubeParent = boxView.CubeParent != null ? boxView.CubeParent : boxView.transform;
                    cubeView.CachedTransform.SetParent(cubeParent, false);
                    _cubeViewBoxIds[i] = cubeRuntime.BoxId;
                }

                // Mỗi slice nhận được tăng độ đầy của cube thêm 1/10.
                cubeView.SetSize(cubeRuntime.Size * cubeRuntime.FillRatio);
                cubeView.CachedTransform.SetPositionAndRotation(
                    _mapBuilder.GetFilledCubeWorldPosition(boxView, cubeRuntime), boxView.transform.rotation);
                cubeView.IsSecret.Value = cubeRuntime.IsSecret;
                boxView.Cubes.Add(cubeView);
            }
        }

        private void SyncSliceViews()
        {
            for (int i = 0; i < _sliceViews.Length; i++)
            {
                var sliceRuntime = _session.Slices[i];
                if (sliceRuntime.Location == SliceLocation.Inactive)
                    continue;

                Slice sliceView = GetOrCreateSliceView(i, sliceRuntime);
                PathRuntime path = _session.Paths[sliceRuntime.PathId];
                path.GetPose(sliceRuntime.Distance, out Vector3 position, out Vector3 tangent);
                Vector3 localPosition = position + Vector3.up;
                Quaternion localRotation = GetSlicePathRotation(tangent);

                if (sliceRuntime.Location == SliceLocation.Emitting)
                {
                    float progress = Mathf.Clamp01(sliceRuntime.EmissionTime / PuzzleSession.EmissionDuration);
                    var sourceBox = _mapBuilder.Boxes[sliceRuntime.SourceBoxId];
                    Vector3 start = _mapBuilder.GeneratedRoot.InverseTransformPoint(
                        _mapBuilder.GetSliceWorldPosition(sourceBox, sliceRuntime.SlotIndex));
                    localPosition = Vector3.Lerp(start, localPosition, progress);
                    localPosition.y += 4 * .6f * progress * (1 - progress);
                    Quaternion startRotation = Quaternion.Inverse(_mapBuilder.GeneratedRoot.rotation)
                                               * sourceBox.transform.rotation;
                    localRotation = Quaternion.Slerp(startRotation, localRotation, progress);
                }
                else if (sliceRuntime.Location == SliceLocation.Receiving)
                {
                    float receiveProgress = GetEasedReceiveProgress(sliceRuntime);
                    localPosition = GetReceivingSliceLocalPosition(sliceRuntime, localPosition, receiveProgress);
                    localRotation = GetReceivingSliceLocalRotation(sliceRuntime, localRotation, receiveProgress);
                }

                sliceView.CachedTransform.SetLocalPositionAndRotation(localPosition, localRotation);
            }
        }

        private Slice GetOrCreateSliceView(int index, SliceRuntime sliceRuntime)
        {
            var sliceView = _sliceViews[index];
            if (sliceView != null)
                return sliceView;

            sliceView = _sliceFactory.Create(sliceRuntime);
            _sliceViews[index] = sliceView;
            sliceView.CachedTransform.SetParent(_mapBuilder.GeneratedRoot, false);
            return sliceView;
        }

        private static float GetEasedReceiveProgress(SliceRuntime sliceRuntime)
        {
            float progress = Mathf.Clamp01(sliceRuntime.ReceiveTime / PuzzleSession.ReceiveDuration);
            return progress * progress * (3 - 2 * progress);
        }

        private Vector3 GetReceivingSliceLocalPosition(SliceRuntime sliceRuntime, Vector3 startLocalPosition,
            float receiveProgress)
        {
            var targetBoxView = _mapBuilder.Boxes[sliceRuntime.BoxRuntime.Id];
            Vector3 targetWorldPosition = _mapBuilder.GetSliceWorldPosition(targetBoxView, sliceRuntime.SlotIndex);
            // View nằm dưới GeneratedRoot nên phải đổi vị trí slot từ world-space sang local-space.
            Vector3 targetLocalPosition = _mapBuilder.GeneratedRoot.InverseTransformPoint(targetWorldPosition);

            return Vector3.Lerp(startLocalPosition, targetLocalPosition, receiveProgress);
        }

        private Quaternion GetReceivingSliceLocalRotation(SliceRuntime sliceRuntime, Quaternion startLocalRotation,
            float receiveProgress)
        {
            var targetBoxView = _mapBuilder.Boxes[sliceRuntime.BoxRuntime.Id];
            // Góc quay của box ở world-space; slice dùng local-space của GeneratedRoot.
            Quaternion targetLocalRotation = Quaternion.Inverse(_mapBuilder.GeneratedRoot.rotation)
                                             * targetBoxView.transform.rotation;
            return Quaternion.Slerp(startLocalRotation, targetLocalRotation, receiveProgress);
        }

        private static Quaternion GetSlicePathRotation(Vector3 direction)
        {
            direction.y = 0;
            if (direction.sqrMagnitude > MinPathDirectionSqrMagnitude)
                return Quaternion.LookRotation(direction, Vector3.up);

            return Quaternion.identity;
        }

        private static void ReturnSlice(Slice slice)
        {
            if (slice == null) return;
            try
            {
                slice.ReturnToPool();
            }
            catch (ObjectDisposedException)
            {
                UnityEngine.Object.Destroy(slice.gameObject);
            }
        }

        private void ClearBindings()
        {
            _touch.IsActive = false;
            for (int i = 0; i < _sliceViews.Length; i++) ReturnSlice(_sliceViews[i]);
            for (int i = 0; i < _cubeViews.Length; i++)
                if (_cubeViews[i] != null)
                    _mapBuilder.ReleaseCubeView(_cubeViews[i]);
            _cubeViews = Array.Empty<Cube>();
            _sliceViews = Array.Empty<Slice>();
            _cubeViewBoxIds = Array.Empty<int>();
            _session.Clear();
        }

        [Route]
        private void OnCommand(DoneBoxCommand command)
        {
            var box = command.BoxRuntime;
            var boxView = _mapBuilder.Boxes[box.Id];
            var doneColor = _session.Cubes[box.GetCubeId(0)].ColorId;
            _session.UnlockColorLock(doneColor);
            foreach (var boxLock in _mapBuilder.BoxLocks)
            {
                if (boxLock.ColorId == doneColor)
                {
                    boxLock.UnlockBox().Forget();
                }
            }

            for (int i = 0; i < box.Count; i++)
            {
                var cubeId = box.GetCubeId(i);
                var cubeRunTime = _session.Cubes[cubeId];
                var cubeView = _cubeViews[cubeId];
                cubeView.ReturnToPool();
            }

            var cubeFinish =
                _cubeFinishFactory.Create(boxView.transform.position, boxView.transform.eulerAngles, doneColor);
            cubeFinish.PlayAnimation();
            cubeFinish.ActiveSprite(true);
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
