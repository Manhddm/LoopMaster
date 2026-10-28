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
        public const float EmissionJumpHeight = 1f;
        public const float ReceiveJumpHeight = 2f;

        [SerializeField] private MeshRenderer meshRenderer;
        [SerializeField] private float offsetY = 0.4f;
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
        // Thứ tự đợt phát của khay nguồn khi lát này được nhả ra; dùng để biết lát còn thuộc đợt đang nhả hay không.
        internal long BatchOrder;
        // Thứ tự nhả trong đợt (0 = lát đầu tiên, xuất phát trước).
        internal int BatchIndex;
        // Quãng đường còn phải chờ sau khi cả đợt nhả xong, để các lát tách nhau đúng SliceSpacing khi xuất phát.
        internal float ReleaseWait;

        /// <summary>
        /// Phân phối điểm đáp ở miệng khay theo tỉ lệ 3 - 3 - 4 từ xa nhất ra gần nhất:
        /// - 3 lát đầu (0, 1, 2): spot 0 (xa nhất, offset = 2 * SliceSpacing)
        /// - 3 lát giữa (3, 4, 5): spot 1 (ở giữa, offset = 1 * SliceSpacing)
        /// - 4 lát cuối (6, 7, 8, 9): spot 2 (gần nhất, offset = 0 * SliceSpacing)
        /// </summary>
        public static int LandingSpotIndex(int batchIndex)
        {
            int sub = batchIndex % PerCube;
            if (sub < 3) return 0;
            if (sub < 6) return 1;
            return 2;
        }

        public static float LandingSpotOffset(int spotIndex) =>
            (LandingSpots - 1 - spotIndex) * PathTrafficSystem.SliceSpacing;

        /// <summary>Độ lệch dọc ray (so với miệng khay) của điểm đáp ứng với thứ tự lát trong đợt.</summary>
        internal static float LandingOffset(int batchIndex) =>
            LandingSpotOffset(LandingSpotIndex(batchIndex));

        /// <summary>
        /// Quãng đường chờ sau khi khay kết thúc nhả đợt, để cả đoàn lát tách đều đúng khoảng cách SliceSpacing khi xuất phát:
        /// - spot 0: wait = (batchIndex - 0) * SliceSpacing
        /// - spot 1: wait = (batchIndex - 1) * SliceSpacing
        /// - spot 2: wait = (batchIndex - 2) * SliceSpacing
        /// Tổng quát: (batchIndex - spotIndex) * SliceSpacing
        /// </summary>
        public static float CalculateReleaseWait(int batchIndex) =>
            (batchIndex - LandingSpotIndex(batchIndex)) * PathTrafficSystem.SliceSpacing;

        public bool IsInBatchOf(Box box) => Source == box && BatchOrder == box.EmissionOrder &&
            (Location == SliceLocation.Emitting || IsHeldOnPath);

        public bool IsHeldOnPath => Location == SliceLocation.OnPath && Source != null &&
            Source.IsEmitting && Source.EmissionOrder == BatchOrder;

        private bool _returned;
        private Vector3 _initialScale = Vector3.one;
        private bool _initialScaleCaptured;

        private void Awake()
        {
            CachedTransform = transform;
            CaptureInitialScale();
        }

        /// <summary>
        /// Ghi lại scale chuẩn của lát khi nằm trên ray (lấy từ prefab). Chỉ ghi một lần để các thay đổi
        /// scale tạm thời (nhảy ra ray, nhảy vào khay, tween undo) không làm hỏng giá trị chuẩn.
        /// </summary>
        private void CaptureInitialScale()
        {
            if (_initialScaleCaptured) return;
            _initialScale = CachedTransform.localScale;
            _initialScaleCaptured = true;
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
            // Bật object trước khi đổi scale: nếu Awake chưa chạy (prefab đang inactive) thì Awake sẽ chụp
            // đúng scale của prefab làm _initialScale, thay vì chụp nhầm scale tạm của khay.
            gameObject.SetActive(true);
            CaptureInitialScale();
            CachedTransform.localScale = Vector3.one;
            Type = type;
            Source = source;
            Target = null;
            Path = source.Path;
            // Đợt được chia ra 3 điểm đáp theo thứ tự 3 - 3 - 4 từ xa nhất ra gần nhất.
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
            // Trả scale về chuẩn của ray để lát không mang scale dở dang (tween undo bị hủy, pha nhảy dở)
            // sang lần tái sử dụng sau.
            if (_initialScaleCaptured) CachedTransform.localScale = _initialScale;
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
            // Kết thúc pha nhảy (progress = 1) phải chạm đúng scale chuẩn của ray, không để lại sai số
            // do deltaTime của frame cuối.
            CachedTransform.localScale = progress >= 1f
                ? _initialScale
                : Vector3.Lerp(Vector3.one, _initialScale, Mathf.SmoothStep(0f, 1f, progress));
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
            // Kết thúc pha nhảy (progress = 1) phải chạm đúng scale đầy đủ trong khay.
            CachedTransform.localScale = progress >= 1f
                ? Vector3.one
                : Vector3.Lerp(_initialScale, Vector3.one, Mathf.SmoothStep(0f, 1f, progress));
        }

        /// <summary>Ép ngay scale về đúng kích thước chuẩn của ray (kết thúc pha nhảy ra ray).</summary>
        internal void SnapToRoadScale() => CachedTransform.localScale = _initialScale;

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

            // Lát đã đáp xuống ray: giữ nguyên scale (đã được SnapToRoadScale chốt lúc chuyển sang OnPath).
            // Không ghi localScale ở đây vì undo đang chạy tween fade-out scale trên chính các lát này.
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
