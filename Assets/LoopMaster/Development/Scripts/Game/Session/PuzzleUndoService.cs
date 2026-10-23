using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using LitMotion;
using LoopMaster.Development.Scripts.Game.Boxs;
using LoopMaster.Development.Scripts.Game.Cubes;
using LoopMaster.Development.Scripts.Game.Factory.Cube;
using LoopMaster.Development.Scripts.Game.Map;
using R3;
using UnityEngine;

namespace LoopMaster.Development.Scripts.Game.Session
{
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

    /// <summary>
    /// Quản lý việc ghi nhận nước đi gần nhất, kiểm tra điều kiện hoàn tác,
    /// đếm ngược giải cứu khi tắc đường (jam rescue), và thực thi hoàn tác lát/khối.
    /// </summary>
    public sealed class PuzzleUndoService
    {
        public const float UndoRescueDuration = 5f;

        private readonly UndoMoveRecord _cachedRecord = new();
        private UndoMoveRecord _lastRecord;
        private bool _isWaitingRescue;
        private float _rescueTimer;

        public ReactiveProperty<bool> IsWaitingUndoRescue { get; } = new(false);
        public ReactiveProperty<bool> CanUseUndo { get; } = new(false);

        public UndoMoveRecord LastRecord => _lastRecord;

        public void Clear()
        {
            _lastRecord = null;
            _isWaitingRescue = false;
            IsWaitingUndoRescue.Value = false;
            CanUseUndo.Value = false;
            _rescueTimer = 0f;
            _cachedRecord.Reset();
        }

        public void InvalidateRecord()
        {
            _lastRecord = null;
            CanUseUndo.Value = false;
        }

        public UndoMoveRecord BeginRecord(Box source, int color, long emissionOrder, int amount, int remainingAfterSend)
        {
            _cachedRecord.Reset();
            _cachedRecord.SourceBox = source;
            _cachedRecord.ColorId = color;
            _cachedRecord.EmissionOrder = emissionOrder;
            _cachedRecord.TotalSlicesSent = amount;
            _cachedRecord.RemainingSlicesAfterSend = remainingAfterSend;
            return _cachedRecord;
        }

        public void CommitRecord()
        {
            _lastRecord = _cachedRecord;
        }

        public void TrackActiveSlice(Slice slice, Box source)
        {
            if (_lastRecord != null && _lastRecord.SourceBox == source && _lastRecord.EmissionOrder == source.EmissionOrder)
            {
                _lastRecord.ActiveSlices.Add(slice);
            }
        }

        public void HandleSliceCommitted(Slice slice, Box box)
        {
            if (_lastRecord != null && _lastRecord.ActiveSlices.Remove(slice))
            {
                if (!_lastRecord.CommittedSlicesByTarget.ContainsKey(box))
                    _lastRecord.CommittedSlicesByTarget[box] = 0;
                _lastRecord.CommittedSlicesByTarget[box]++;
            }
        }

        public bool CanUndo(PuzzleState currentState, IReadOnlyList<Slice> slices)
        {
            if (_lastRecord == null || _lastRecord.SourceBox == null)
                return false;

            if (currentState != PuzzleState.Playing && !_isWaitingRescue)
                return false;

            // Có lát đang bay ra ray (Emitting) hoặc đang bay vào khay (Receiving) thì chưa hoàn tác được:
            // lát đang ở giữa quỹ đạo parabol, thu hồi lúc này sẽ để lại chuyển động/scale dở dang.
            if (HasSlicesInTransit(slices))
                return false;

            var source = _lastRecord.SourceBox;
            if (source.IsCompleted || source.IsLocked)
                return false;

            // Điều kiện: Khay A chưa có màu khác đi vào (chưa nhận thêm lát nào và không có lát đang đặt chỗ)
            int currentUnemittedFromRecord = source.PendingEmission;
            int currentBaseSlices = source.StoredSlices - currentUnemittedFromRecord;
            if (source.ReservedSlices > 0 || currentBaseSlices != _lastRecord.RemainingSlicesAfterSend)
                return false;

            // Điều kiện: Không có Khay B nào nhận lát của đợt này mà đã đóng nắp (IsCompleted)
            foreach (var kvp in _lastRecord.CommittedSlicesByTarget)
            {
                if (kvp.Key != null && kvp.Key.IsCompleted)
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Kiểm tra còn lát nào đang chuyển tiếp giữa khay và ray hay không (đi vào ray hoặc đi ra khỏi ray).
        /// </summary>
        private static bool HasSlicesInTransit(IReadOnlyList<Slice> slices)
        {
            if (slices == null) return false;
            for (int i = 0; i < slices.Count; i++)
            {
                var slice = slices[i];
                if (slice == null) continue;
                var location = slice.Location;
                if (location == SliceLocation.Emitting || location == SliceLocation.Receiving)
                    return true;
            }
            return false;
        }

        public void UpdateCanUndo(PuzzleState currentState, IReadOnlyList<Slice> slices)
        {
            CanUseUndo.Value = CanUndo(currentState, slices);
        }

        public void TickRescue(float deltaTime, Action onTimeout)
        {
            if (!_isWaitingRescue) return;

            _rescueTimer -= deltaTime;
            if (_rescueTimer <= 0f)
            {
                _isWaitingRescue = false;
                IsWaitingUndoRescue.Value = false;
                onTimeout?.Invoke();
            }
        }

        public void EvaluateJamRescue(bool isJammed, PuzzleState currentState, IReadOnlyList<Slice> slices, Action onFailed)
        {
            if (isJammed)
            {
                if (CanUndo(currentState, slices))
                {
                    if (!_isWaitingRescue)
                    {
                        _isWaitingRescue = true;
                        IsWaitingUndoRescue.Value = true;
                        _rescueTimer = UndoRescueDuration;
                    }
                }
                else
                {
                    if (_isWaitingRescue)
                    {
                        _isWaitingRescue = false;
                        IsWaitingUndoRescue.Value = false;
                    }
                    onFailed?.Invoke();
                }
            }
            else
            {
                if (_isWaitingRescue)
                {
                    _isWaitingRescue = false;
                    IsWaitingUndoRescue.Value = false;
                }
            }
        }

        public void CancelRescue()
        {
            _isWaitingRescue = false;
            IsWaitingUndoRescue.Value = false;
            _rescueTimer = 0f;
        }

        public async UniTask<bool> ExecuteUndoWithAnimationAsync(
            RoadLedger road,
            ICubeFactory cubeFactory,
            MapBuilder layout,
            Action onReevaluate,
            PuzzleState currentState,
            IReadOnlyList<Slice> slices,
            CancellationToken cancellationToken = default)
        {
            if (!CanUndo(currentState, slices)) return false;

            var record = _lastRecord;
            _lastRecord = null;
            CanUseUndo.Value = false;
            CancelRescue();

            var source = record.SourceBox;
            var emptiedCubes = new List<Cube>();

            // 1. Tạm dừng di chuyển: Hủy số lượng lát đang chờ nhả tại Khay A
            int cancelledPending = source.CancelPendingEmission();
            road.CancelReserved(source.Path, cancelledPending);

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
                    road.CancelReserved(slice.Path, 1);
                    slice.Deactivate();
                }
                else if (slice.Location == SliceLocation.OnPath)
                {
                    road.ReleaseOccupied(slice.Path);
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

            var sourceLane = road.GetLane(source.Path);
            if (sourceLane != null && sourceLane.EmittingBox == source && !source.IsEmitting)
            {
                sourceLane.EmittingBox = null;
            }

            // 4. Khôi phục Cube tại Khay A và Scale/Fade In (0.25s Ease.OutBack)
            var restoredCubes = new List<Cube>();
            for (int i = 0; i < record.EmittedCubes.Count; i++)
            {
                var (cubeType, sliceCount) = record.EmittedCubes[i];
                var cube = cubeFactory.Create(cubeType, layout);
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

            onReevaluate?.Invoke();
            return true;
        }
    }
}
