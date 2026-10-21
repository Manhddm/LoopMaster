using LoopMaster.Development.Scripts.Game.Session;
using System;
using LitMotion;
using LoopMaster.Core.Actor.Path;
using LoopMaster.Core.Domain;
using LoopMaster.Development.Scripts.Game.Boxs;
using LoopMaster.Development.Scripts.Game.Map;
using LoopMaster.Scripts.Pools;
using UnityEngine;
using uPools;

namespace LoopMaster.Development.Scripts.Game
{
    public class Slice : MonoBehaviour, IReturnable<Slice>, IPoolCallbackReceiver
    {
        public const int PerCube = 10;
        [SerializeField] private MeshRenderer meshRenderer;
        [SerializeField] private float offsetY = 0.4f;
        private Transform _cachedTransform;
        public Transform CachedTransform
        {
            get => _cachedTransform != null ? _cachedTransform : (_cachedTransform = transform);
            private set => _cachedTransform = value;
        }
        public int Type { get; private set; }
        public int ColorId => Type > 200 ? Type - 200 : Type > 100 ? Type - 100 : Type;
        public PathRuntime Path { get; internal set; }
        public Box Source { get; private set; }
        public Box Target { get; internal set; }
        public float Distance { get; internal set; }
        public float Travelled { get; internal set; }
        public float ReceiveTime { get; internal set; }
        public float EmissionTime { get; internal set; }
        public int SlotIndex { get; internal set; }
        public SliceLocation Location { get; internal set; }
        internal long GatePassOrder;
        private bool _returned;
        private Vector3 _initialScale = Vector3.one;
        private readonly ManualMotionDispatcher _motionDispatcher = new ManualMotionDispatcher();
        private MotionHandle _jumpMotion;
        private MotionHandle _jumpScaleMotion;
        private bool _jumpMotionStarted;
        private void Awake()
        {
            CachedTransform = transform;
            _initialScale = CachedTransform.localScale;
        }
        public void OnRent() => _returned = false;
        public void OnReturn()
        {
            _jumpMotion.TryCancel();
            _motionDispatcher.Reset();
            _jumpMotionStarted = false;
            ResetState();
            CachedTransform.localScale = _initialScale;
            _returned = true;
        }

        internal void BeginEmission(int type, Box source, int slotIndex)
        {
            ResetMotion();
            CachedTransform.localScale = Vector3.one;
            Type = type;
            Source = source;
            Target = null;
            Path = source.Path;
            Distance = Path.Wrap(source.PortDistance);
            SlotIndex = slotIndex;
            Travelled = ReceiveTime = EmissionTime = 0;
            GatePassOrder = 0;
            Location = SliceLocation.Emitting;
            gameObject.SetActive(true);
        }

        internal void BeginReceive(Box target)
        {
            ResetMotion();
            CachedTransform.localScale = _initialScale;
            Target = target;
            SlotIndex = target.ReserveSlice(ColorId);
            Distance = target.PortDistance;
            ReceiveTime = 0;
            Location = SliceLocation.Receiving;
        }

        internal void Deactivate()
        {
            ResetState();
            gameObject.SetActive(false);
        }

        private void ResetState()
        {
            ResetMotion();
            Type = 0;
            Path = null;
            Source = Target = null;
            Distance = Travelled = ReceiveTime = EmissionTime = 0;
            SlotIndex = -1;
            GatePassOrder = 0;
            Location = SliceLocation.Inactive;
        }

        private void ResetMotion()
        {
            _jumpMotion.TryCancel();
            _jumpScaleMotion.TryCancel();
            _motionDispatcher.Reset();
            _jumpMotionStarted = false;
        }

        /// <summary>
        /// Khởi tạo trạng thái đưa lát nhảy từ khay nguồn ra đường ray.
        /// </summary>
        internal void JumpToRoad(int type, Box source, int slotIndex) => BeginEmission(type, source, slotIndex);

        /// <summary>
        /// Khởi tạo trạng thái đưa lát nhảy từ đường ray vào khay đích.
        /// </summary>
        internal void JumpToBox(Box target) => BeginReceive(target);

        /// <summary>
        /// Xử lý cập nhật vị trí và góc quay khi đưa lát nhảy từ khay nguồn ra đường ray (quỹ đạo parabol).
        /// </summary>
        public void JumpToRoad(MapBuilder layout)
        {
            if (!_jumpMotionStarted)
            {
                _jumpMotionStarted = true;
                _jumpMotion = LMotion.Create(0f, 1f, PuzzleSession.EmissionDuration)
                    .WithScheduler(_motionDispatcher.Scheduler)
                    .Bind(progress => ApplyRoadPose(layout, progress));
                _jumpScaleMotion = LMotion.Create(Vector3.one, _initialScale, PuzzleSession.EmissionDuration)
                    .WithScheduler(_motionDispatcher.Scheduler)
                    .Bind(scale => CachedTransform.localScale = scale);
            }

            _motionDispatcher.Time = EmissionTime;
        }

        private void ApplyRoadPose(MapBuilder layout, float progress)
        {
            Path.GetPose(Distance, out Vector3 position, out Vector3 tangent);
            Vector3 roadLocalPosition = position + Vector3.up * offsetY;
            tangent.y = 0;
            Quaternion roadLocalRotation = tangent.sqrMagnitude > .00001f
                ? Quaternion.LookRotation(tangent, Vector3.up) : Quaternion.identity;

            progress = Mathf.Clamp01(progress);
            Vector3 start = layout.GeneratedRoot.InverseTransformPoint(layout.GetSliceWorldPosition(Source, SlotIndex));
            Vector3 localPosition = Vector3.Lerp(start, roadLocalPosition, progress);
            localPosition.y += 4 * .6f * progress * (1 - progress);

            Quaternion startRotation = Quaternion.Inverse(layout.GeneratedRoot.rotation) * Source.transform.rotation;
            Quaternion localRotation = Quaternion.Slerp(startRotation, roadLocalRotation, progress);

            CachedTransform.SetLocalPositionAndRotation(localPosition, localRotation);
        }

        /// <summary>
        /// Xử lý cập nhật vị trí và góc quay khi đưa lát nhảy từ đường ray vào khay đích (nội suy smooth step).
        /// </summary>
        public void JumpToBox(MapBuilder layout)
        {
            if (!_jumpMotionStarted)
            {
                _jumpMotionStarted = true;
                _jumpMotion = LMotion.Create(0f, 1f, PuzzleSession.ReceiveDuration)
                    .WithEase(Ease.InOutCubic)
                    .WithScheduler(_motionDispatcher.Scheduler)
                    .Bind(progress => ApplyBoxPose(layout, progress));
                _jumpScaleMotion = LMotion.Create(_initialScale, Vector3.one, PuzzleSession.ReceiveDuration)
                    .WithEase(Ease.InOutCubic)
                    .WithScheduler(_motionDispatcher.Scheduler)
                    .Bind(scale => CachedTransform.localScale = scale);
            }

            _motionDispatcher.Time = ReceiveTime;
        }

        private void ApplyBoxPose(MapBuilder layout, float progress)
        {
            Path.GetPose(Distance, out Vector3 position, out Vector3 tangent);
            Vector3 roadLocalPosition = position + Vector3.up * offsetY;
            tangent.y = 0;
            Quaternion roadLocalRotation = tangent.sqrMagnitude > .00001f
                ? Quaternion.LookRotation(tangent, Vector3.up) : Quaternion.identity;

            progress = Mathf.Clamp01(progress);
            Vector3 target = layout.GeneratedRoot.InverseTransformPoint(layout.GetSliceWorldPosition(Target, SlotIndex));
            Vector3 localPosition = Vector3.Lerp(roadLocalPosition, target, progress);

            Quaternion targetRotation = Quaternion.Inverse(layout.GeneratedRoot.rotation) * Target.transform.rotation;
            Quaternion localRotation = Quaternion.Slerp(roadLocalRotation, targetRotation, progress);

            CachedTransform.SetLocalPositionAndRotation(localPosition, localRotation);
        }

        internal void UpdatePose(MapBuilder layout)
        {
            if (Location == SliceLocation.Inactive) return;

            if (Location == SliceLocation.Emitting)
            {
                JumpToRoad(layout);
                return;
            }

            if (Location == SliceLocation.Receiving)
            {
                JumpToBox(layout);
                return;
            }

            Path.GetPose(Distance, out Vector3 position, out Vector3 tangent);
            Vector3 localPosition = position + Vector3.up * offsetY;
            tangent.y = 0;
            Quaternion localRotation = tangent.sqrMagnitude > .00001f
                ? Quaternion.LookRotation(tangent, Vector3.up) : Quaternion.identity;
            CachedTransform.SetLocalPositionAndRotation(localPosition, localRotation);
        }

        public void SetMaterial(Material material) => meshRenderer.sharedMaterial = material;
        public void ReturnToPool()
        {
            if (_returned) return;
            _returned = true;
            try { ReturnAction?.Invoke(this); }
            catch (ObjectDisposedException)
            {
                OnReturn();
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
            }
        }
        public Action<Slice> ReturnAction { get; set; }
    }
    public enum SliceLocation { Inactive, OnPath, Receiving, Emitting }
}
