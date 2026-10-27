using LoopMaster.Development.Scripts.Game.Session;
using System;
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
        // Số điểm đáp ở miệng khay: 3 điểm, phân phối theo quy tắc 3 - 3 - 4 từ xa nhất ra gần nhất.
        public const int LandingSpots = 3;
        public const float DefaultJumpPower = 2.2f;
        public const float EmissionJumpHeight = DefaultJumpPower;
        public const float ReceiveJumpHeight = DefaultJumpPower;
        public static readonly Vector3 DefaultTransferBeltScale = new Vector3(0.68f, 0.60f, 1.20f);
        public static readonly Vector3 DefaultBoxScale = Vector3.one;

        [Header("Hiển Thị & Vị Trí")]
        [SerializeField] private MeshRenderer meshRenderer;
        [SerializeField] private float offsetY = 0.4f;

        [Header("Timing Config")]
        [Tooltip("Độ cao cung nhảy DOJump (2.2)")]
        [SerializeField] private float jumpPower = DefaultJumpPower;

        [Header("Scale Config (Squash & Stretch)")]
        [Tooltip("Scale của Slice khi nằm trên băng chuyền (0.68, 0.6, 1.2)")]
        [SerializeField] private Vector3 transferBeltScale = new Vector3(0.68f, 0.60f, 1.20f);

        [Tooltip("Scale chuẩn của Slice khi nằm trong Box")]
        [SerializeField] private Vector3 boxScale = Vector3.one;

        private Transform _cachedTransform;
        public Transform CachedTransform
        {
            get => _cachedTransform != null ? _cachedTransform : (_cachedTransform = transform);
            private set => _cachedTransform = value;
        }
        public int Type { get; private set; }
        internal void SetType(int type) => Type = type;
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
        internal long BatchOrder;
        internal int BatchIndex;
        internal float ReleaseWait;

        public static int LandingSpotIndex(int batchIndex)
        {
            int sub = batchIndex % PerCube;
            if (sub < 3) return 0;
            if (sub < 6) return 1;
            return 2;
        }

        public static float LandingSpotOffset(int spotIndex) =>
            (LandingSpots - 1 - spotIndex) * PathTrafficSystem.SliceSpacing;

        internal static float LandingOffset(int batchIndex) =>
            LandingSpotOffset(LandingSpotIndex(batchIndex));

        public static float CalculateReleaseWait(int batchIndex) =>
            (batchIndex - LandingSpotIndex(batchIndex)) * PathTrafficSystem.SliceSpacing;

        public bool IsInBatchOf(Box box) => Source == box && BatchOrder == box.EmissionOrder &&
            (Location == SliceLocation.Emitting || IsHeldOnPath);

        public bool IsHeldOnPath => Location == SliceLocation.OnPath && Source != null &&
            Source.IsEmitting && Source.EmissionOrder == BatchOrder;

        private bool _returned;

        private void Awake()
        {
            CachedTransform = transform;
            EnsureScaleConfigInitialized();
            CachedTransform.localScale = transferBeltScale;
        }

        private void EnsureScaleConfigInitialized()
        {
            if (jumpPower <= 0f) jumpPower = DefaultJumpPower;
            if (transferBeltScale.sqrMagnitude < 0.0001f) transferBeltScale = DefaultTransferBeltScale;
            if (boxScale.sqrMagnitude < 0.0001f) boxScale = DefaultBoxScale;
        }

        public void OnRent() => _returned = false;
        public void OnReturn()
        {
            ResetMotion();
            ResetState();
            EnsureScaleConfigInitialized();
            CachedTransform.localScale = transferBeltScale;
            _returned = true;
        }

        internal void BeginEmission(int type, Box source, int slotIndex)
        {
            ResetMotion();
            gameObject.SetActive(true);
            EnsureScaleConfigInitialized();
            CachedTransform.localScale = boxScale;
            Type = type;
            Source = source;
            Target = null;
            Path = source.Path;
            BatchIndex = source.EmittedInBatch++;
            Distance = Path.Wrap(source.PortDistance + LandingOffset(BatchIndex));
            ReleaseWait = CalculateReleaseWait(BatchIndex);
            BatchOrder = source.EmissionOrder;
            SlotIndex = slotIndex;
            Travelled = ReceiveTime = EmissionTime = 0;
            GatePassOrder = 0;
            Location = SliceLocation.Emitting;
        }

        internal void BeginReceive(Box target)
        {
            ResetMotion();
            EnsureScaleConfigInitialized();
            CachedTransform.localScale = transferBeltScale;
            Target = target;
            SlotIndex = target.ReserveSlice(ColorId);
            Distance = target.PortDistance;
            ReceiveTime = 0;
            Location = SliceLocation.Receiving;
        }

        internal void Deactivate()
        {
            ResetState();
            EnsureScaleConfigInitialized();
            CachedTransform.localScale = transferBeltScale;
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
            BatchOrder = 0;
            BatchIndex = 0;
            ReleaseWait = 0;
            Location = SliceLocation.Inactive;
        }

        private void ResetMotion()
        {
        }

        /// <summary>
        /// Quỹ đạo chuyển động Parabol 3D chuẩn DOJump:
        /// - X và Z nội suy đều (Linear) giữa start và target.
        /// - Y tính theo cung nảy Parabol vật lý: y = Lerp(start.y, target.y, t) + 4 * jumpHeight * t * (1 - t).
        /// Đảm bảo đường cong mượt tuyệt đối, không gãy góc tại đỉnh, khớp 100% với hàm DOJump của DG.Tweening.
        /// </summary>
        public static Vector3 EvaluateParabola(Vector3 start, Vector3 target, float jumpHeight, float progress)
        {
            progress = Mathf.Clamp01(progress);
            float x = Mathf.Lerp(start.x, target.x, progress);
            float z = Mathf.Lerp(start.z, target.z, progress);

            float parabolaY = 4f * jumpHeight * progress * (1f - progress);
            float y = Mathf.Lerp(start.y, target.y, progress) + parabolaY;

            return new Vector3(x, y, z);
        }

        internal void JumpToRoad(int type, Box source, int slotIndex) => BeginEmission(type, source, slotIndex);
        internal void JumpToBox(Box target) => BeginReceive(target);

        /// <summary>
        /// Thực hiện đưa Slice từ Box ra băng chuyền (Jump to Transfer / JumpToRoad):
        /// - Quỹ đạo Parabol chuẩn DOJump (jumpPower = 2.2f, sliceJumpTime = 0.4s).
        /// - Xoay theo hướng ray bằng Ease.InQuad (tăng tốc xoay khi cắm xuống ray).
        /// - Biến dạng Squash & Stretch: dẹt ngang và thuôn dài theo ray với Ease.OutQuad (mặc định DOScale của DG.Tweening).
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
            EnsureScaleConfigInitialized();
            Path.GetPose(Distance, out Vector3 position, out Vector3 tangent);
            Vector3 roadLocalPosition = position + Vector3.up * offsetY;
            tangent.y = 0;
            Quaternion roadLocalRotation = tangent.sqrMagnitude > .00001f
                ? Quaternion.LookRotation(tangent, Vector3.up) : Quaternion.identity;

            // 1. Quỹ đạo nảy Parabol chuẩn DOJump
            Vector3 start = layout.GeneratedRoot.InverseTransformPoint(layout.GetSliceWorldPosition(Source, SlotIndex));
            Vector3 localPosition = EvaluateParabola(start, roadLocalPosition, jumpPower, progress);

            // 2. Xoay theo tiếp tuyến ray với Ease.InQuad (gia tốc xoay khi cắm xuống mặt ray)
            Quaternion startRotation = Quaternion.Inverse(layout.GeneratedRoot.rotation) * Source.transform.rotation;
            float rotationEase = progress * progress;
            Quaternion localRotation = Quaternion.Slerp(startRotation, roadLocalRotation, rotationEase);

            CachedTransform.SetLocalPositionAndRotation(localPosition, localRotation);
            // 3. Biến dạng Squash & Stretch: dẹt ngang, thuôn dài theo ray (Ease.OutQuad theo mặc định DOScale của DG.Tweening)
            float scaleEase = progress * (2f - progress);
            CachedTransform.localScale = progress >= 1f
                ? transferBeltScale
                : Vector3.Lerp(boxScale, transferBeltScale, scaleEase);
        }

        /// <summary>
        /// Thực hiện đưa Slice từ băng chuyền vào Box (Jump to Box):
        /// - Quỹ đạo Parabol nảy vào hộp chuẩn DOJump (jumpPower = 2.2f, sliceJumpTime = 0.4s).
        /// - Xoay theo góc hộp bằng Ease.OutQuad (hãm tốc khi chuẩn bị chạm miệng hộp).
        /// - Khôi phục kích thước ban đầu với Ease.OutQuad (transferBeltScale -> boxScale = 1, 1, 1).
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
            EnsureScaleConfigInitialized();
            Path.GetPose(Distance, out Vector3 position, out Vector3 tangent);
            Vector3 roadLocalPosition = position + Vector3.up * offsetY;
            tangent.y = 0;
            Quaternion roadLocalRotation = tangent.sqrMagnitude > .00001f
                ? Quaternion.LookRotation(tangent, Vector3.up) : Quaternion.identity;

            // 1. Quỹ đạo nảy vào hộp chuẩn DOJump
            Vector3 target = layout.GeneratedRoot.InverseTransformPoint(layout.GetSliceWorldPosition(Target, SlotIndex));
            Vector3 localPosition = EvaluateParabola(roadLocalPosition, target, jumpPower, progress);

            // 2. Xoay theo góc hộp bằng Ease.OutQuad (hãm tốc khi chuẩn bị chạm miệng hộp)
            Quaternion targetRotation = Quaternion.Inverse(layout.GeneratedRoot.rotation) * Target.transform.rotation;
            float rotationEase = progress * (2f - progress);
            Quaternion localRotation = Quaternion.Slerp(roadLocalRotation, targetRotation, rotationEase);

            CachedTransform.SetLocalPositionAndRotation(localPosition, localRotation);
            // 3. Khôi phục kích thước ban đầu trong hộp (0.68, 0.60, 1.20 -> 1, 1, 1).
            float scaleEase = progress * (2f - progress);
            CachedTransform.localScale = progress >= 1f
                ? boxScale
                : Vector3.Lerp(transferBeltScale, boxScale, scaleEase);
        }

        /// <summary>Ép ngay scale về đúng kích thước chuẩn của băng chuyền (kết thúc pha nhảy ra ray).</summary>
        internal void SnapToRoadScale()
        {
            EnsureScaleConfigInitialized();
            CachedTransform.localScale = transferBeltScale;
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
