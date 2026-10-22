using LoopMaster.Development.Scripts.Game.Session;
using System;
using LitMotion;
using LitMotion.Extensions;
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
        public const float EmissionJumpHeight = 3f;
        public const float ReceiveJumpHeight = 3f;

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
        private MotionHandle _punchMotion;

        private void Awake()
        {
            CachedTransform = transform;
            _initialScale = CachedTransform.localScale;
        }

        public void OnRent() => _returned = false;
        public void OnReturn()
        {
            ResetMotion();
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
            _punchMotion.TryCancel();
        }

        /// <summary>
        /// Hiệu ứng nhún nảy (Squash & Stretch) khi lát tiếp đất thành công lên đường ray,
        /// học theo hiệu ứng DOPunchScale(new Vector3(0.15f, -0.1f, 0.15f), 0.15f) của bản gốc.
        /// </summary>
        public void PlayLandingBounce()
        {
            if (!Application.isPlaying) return;
            _punchMotion.TryCancel();
            CachedTransform.localScale = _initialScale;
            _punchMotion = LMotion.Punch.Create(_initialScale, new Vector3(0.15f, -0.1f, 0.15f), 0.15f)
                .WithFrequency(5)
                .BindToLocalScale(CachedTransform)
                .AddTo(this);
        }

        /// <summary>
        /// Quỹ đạo chuyển động Parabol 3D (DOParabolaJumpTo):
        /// - X và Z nội suy đều (Linear) giữa start và target.
        /// - Đỉnh parabol: apexY = max(start.y, target.y) + jumpHeight.
        /// - Nửa thời gian đầu (progress 0 -> 0.5): phóng vút lên đỉnh theo OutQuad.
        /// - Nửa thời gian sau (progress 0.5 -> 1.0): rơi xuống đích theo InQuad.
        /// </summary>
        public static Vector3 EvaluateParabola(Vector3 start, Vector3 target, float jumpHeight, float progress)
        {
            progress = Mathf.Clamp01(progress);
            float x = Mathf.Lerp(start.x, target.x, progress);
            float z = Mathf.Lerp(start.z, target.z, progress);

            float apexY = Mathf.Max(start.y, target.y) + jumpHeight;
            float y;
            if (progress <= 0.5f)
            {
                float u = progress * 2f;
                float easeOut = u * (2f - u);
                y = Mathf.Lerp(start.y, apexY, easeOut);
            }
            else
            {
                float v = (progress - 0.5f) * 2f;
                float easeIn = v * v;
                y = Mathf.Lerp(apexY, target.y, easeIn);
            }

            return new Vector3(x, y, z);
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
        /// Xử lý cập nhật vị trí, góc quay và scale khi đưa lát nhảy từ khay nguồn ra đường ray:
        /// - Quỹ đạo Parabol bay vút từ khay ra ray.
        /// - Scale thu nhỏ dần từ kích thước trong khay (Vector3.one = 1.0) xuống kích thước ray (_initialScale = 0.7).
        /// </summary>
        public void JumpToRoad(MapBuilder layout)
        {
            if (layout == null || layout.GeneratedRoot == null || Source == null || Path == null) return;

            float progress = PuzzleSession.EmissionDuration > 0f
                ? Mathf.Clamp01(EmissionTime / PuzzleSession.EmissionDuration)
                : 1f;

            ApplyRoadPose(layout, progress);
        }

        private void ApplyRoadPose(MapBuilder layout, float progress)
        {
            Path.GetPose(Distance, out Vector3 position, out Vector3 tangent);
            Vector3 roadLocalPosition = position + Vector3.up * offsetY;
            tangent.y = 0;
            Quaternion roadLocalRotation = tangent.sqrMagnitude > .00001f
                ? Quaternion.LookRotation(tangent, Vector3.up) : Quaternion.identity;

            Vector3 start = layout.GeneratedRoot.InverseTransformPoint(layout.GetSliceWorldPosition(Source, SlotIndex));
            Vector3 localPosition = EvaluateParabola(start, roadLocalPosition, EmissionJumpHeight, progress);

            Quaternion startRotation = Quaternion.Inverse(layout.GeneratedRoot.rotation) * Source.transform.rotation;
            Quaternion localRotation = Quaternion.Slerp(startRotation, roadLocalRotation, progress);

            CachedTransform.SetLocalPositionAndRotation(localPosition, localRotation);
            CachedTransform.localScale = Vector3.Lerp(Vector3.one, _initialScale, Mathf.SmoothStep(0f, 1f, progress));
        }

        /// <summary>
        /// Xử lý cập nhật vị trí, góc quay và scale khi đưa lát nhảy từ đường ray vào khay đích:
        /// - Quỹ đạo Parabol bay vút từ ray vào khay.
        /// - Scale phóng to dần từ kích thước ray (_initialScale = 0.7) lên kích thước đầy đặn của Cube trong khay (Vector3.one = 1.0).
        /// </summary>
        public void JumpToBox(MapBuilder layout)
        {
            if (layout == null || layout.GeneratedRoot == null || Target == null || Path == null) return;

            float progress = PuzzleSession.ReceiveDuration > 0f
                ? Mathf.Clamp01(ReceiveTime / PuzzleSession.ReceiveDuration)
                : 1f;

            ApplyBoxPose(layout, progress);
        }

        private void ApplyBoxPose(MapBuilder layout, float progress)
        {
            Path.GetPose(Distance, out Vector3 position, out Vector3 tangent);
            Vector3 roadLocalPosition = position + Vector3.up * offsetY;
            tangent.y = 0;
            Quaternion roadLocalRotation = tangent.sqrMagnitude > .00001f
                ? Quaternion.LookRotation(tangent, Vector3.up) : Quaternion.identity;

            Vector3 target = layout.GeneratedRoot.InverseTransformPoint(layout.GetSliceWorldPosition(Target, SlotIndex));
            Vector3 localPosition = EvaluateParabola(roadLocalPosition, target, ReceiveJumpHeight, progress);

            Quaternion targetRotation = Quaternion.Inverse(layout.GeneratedRoot.rotation) * Target.transform.rotation;
            Quaternion localRotation = Quaternion.Slerp(roadLocalRotation, targetRotation, progress);

            CachedTransform.SetLocalPositionAndRotation(localPosition, localRotation);
            CachedTransform.localScale = Vector3.Lerp(_initialScale, Vector3.one, Mathf.SmoothStep(0f, 1f, progress));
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

        private void OnDestroy()
        {
            _punchMotion.TryCancel();
        }
    }
    public enum SliceLocation { Inactive, OnPath, Receiving, Emitting }
}