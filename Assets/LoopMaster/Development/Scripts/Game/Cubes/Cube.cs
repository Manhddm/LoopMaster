using System;
using LitMotion;
using LitMotion.Extensions;
using LoopMaster.Core.Actor.Cube;
using LoopMaster.Development.Scripts.Game.Map;
using LoopMaster.Scripts.Pools;
using R3;
using Sirenix.OdinInspector;
using UnityEngine;
using uPools;

namespace LoopMaster.Development.Scripts.Game.Cubes
{
    public class Cube : MonoBehaviour, IReturnable<Cube>, IPoolCallbackReceiver
    {
        [SerializeField] private SkinnedMeshRenderer meshRenderer;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private UnityEngine.Animation _animation; 
        public Boxs.Box Box { get; internal set; }
        private Material _realMaterial;
        private Sprite _realSprite;
        private Material _secretMaterial;
        private Sprite _secretSprite;
        private IDisposable _secretSubscription;
        private Vector3 _initialScale = Vector3.one;
        private Transform _cachedTransform;
        public Transform CachedTransform
        {
            get => _cachedTransform != null ? _cachedTransform : (_cachedTransform = transform);
            private set => _cachedTransform = value;
        }
        public int Type { get; private set; }
        public int ColorId => Type > 200 && Type < 300 ? Type - 200 : Type > 100 && Type < 200 ? Type - 100 : Type;
        public int SliceCount { get; private set; }
        public float FillRatio => SliceCount / (float)Slice.PerCube;
        public int NumLock { get; private set; }
        public bool IsFixed { get; private set; }
        public int GroupKeyId { get; private set; }
        public int SlotIndex { get; private set; } = -1;
        private MapBuilder _layout;
        private bool _returned;
        private float _feedbackTime;
        private bool _feedbackActive;
        private Color _feedbackColor;
        private MotionHandle _receiveFeedbackMotion;
        private MotionHandle _swapMotion;
        // Thông số lấy từ bản gốc: 3 nhịp × 0.2 s, tách sườn ±0.5 theo trục X local của khay.
        private const float SwapBeatDuration = 0.2f;
        private const float SwapSideOffset = 0.5f;

        internal void Initialize(CubeData data, MapBuilder layout = null)
        {
            Initialize(data.Type, layout);
            IsSecret.Value = data.IsSecret == 1;
            NumLock = data.NumLock;
            IsFixed = data.IsFixed == 1;
            GroupKeyId = data.GroupKeyId;
        }

        internal void Initialize(int type, MapBuilder layout = null)
        {
            Type = type;
            SliceCount = Slice.PerCube;
            NumLock = GroupKeyId = 0;
            IsFixed = false;
            IsSecret.Value = false;
            _layout = layout;
            _returned = false;
        }

        internal void Attach(Boxs.Box box, int slot)
        {
            Box = box;
            SlotIndex = slot;
            CachedTransform.SetParent(box.CubeParent != null ? box.CubeParent : box.transform, false);
            RefreshPose();
        }

        internal void SetSliceCount(int count)
        {
            SliceCount = count;
            RefreshPose();
        }

        private void RefreshPose()
        {
            // Slice nhận giữa lúc đang bay hoán đổi thì pose thật thắng, huỷ animation.
            CancelSwapMotion();
            SetSize(FillRatio);
            if (_layout != null && Box != null)
                CachedTransform.SetPositionAndRotation(_layout.GetFilledCubeWorldPosition(Box, this), Box.transform.rotation);
        }

        internal void UpdateSlotAfterSwap(int newSlotIndex, bool animate = false, bool isLeft = false)
        {
            CancelSwapMotion();
            SlotIndex = newSlotIndex;
            if (!animate || !Application.isPlaying)
            {
                RefreshPose();
                return;
            }

            // Dữ liệu (SlotIndex) chốt ngay để invariant không thấy trạng thái trung gian;
            // chỉ phần nhìn chạy animation trong lòng khay.
            Vector3 startLocal = CachedTransform.localPosition;
            RefreshPose();
            Vector3 targetLocal = CachedTransform.localPosition;
            CachedTransform.localPosition = startLocal;
            PlaySwapSequence(startLocal, targetLocal, isLeft);
        }

        internal void UpdateSlotAfterShuffle(int newSlotIndex, bool animate = false, bool isLeft = false) =>
            UpdateSlotAfterSwap(newSlotIndex, animate, isLeft);

        /// <summary>
        /// Ba nhịp 0.2 s theo bản gốc (<c>Box::PlayCubeShuffle</c>): tách ngang ra sườn khay,
        /// trượt dọc tới slot mới, rồi khép vào tâm. Unscaled time để không phụ thuộc Time.timeScale.
        /// </summary>
        private void PlaySwapSequence(Vector3 start, Vector3 target, bool isLeft)
        {
            // Bên trái/vai phải của khay là trục X local của CubeParent (Cube nằm trong parent này).
            float side = isLeft ? -SwapSideOffset : SwapSideOffset;
            Vector3 split = new Vector3(start.x + side, start.y, start.z);
            Vector3 slide = new Vector3(target.x + side, target.y, target.z);
            _swapMotion = LSequence.Create()
                .Append(LMotion.Create(start, split, SwapBeatDuration)
                    .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                    .BindToLocalPosition(CachedTransform))
                .Append(LMotion.Create(split, slide, SwapBeatDuration)
                    .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                    .BindToLocalPosition(CachedTransform))
                .Append(LMotion.Create(slide, target, SwapBeatDuration)
                    .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                    .BindToLocalPosition(CachedTransform))
                .Run();
        }

        private void CancelSwapMotion() => _swapMotion.TryCancel();
        public Material Material 
        {
            get => meshRenderer.sharedMaterial;
            set => meshRenderer.sharedMaterial = value;
        }

        public ReactiveProperty<bool> IsSecret = new();

        private void Awake()
        {
            CachedTransform = transform;
            _initialScale = CachedTransform.localScale;
            EnsureSelectionCollider();
            _secretSubscription = IsSecret.Subscribe(RefreshVisual);
        }

        private void EnsureSelectionCollider()
        {
            if (meshRenderer == null || meshRenderer.sharedMesh == null || GetComponentInChildren<Collider>() != null) return;
            // Exported skinned renderers can have zero localBounds. Mesh bounds remain source-backed.
            var bounds = meshRenderer.localBounds;
            if (bounds.size.sqrMagnitude < .000001f) bounds = meshRenderer.sharedMesh.bounds;
            var matrix = CachedTransform.worldToLocalMatrix * meshRenderer.transform.localToWorldMatrix;
            Vector3 x = matrix.MultiplyVector(new Vector3(bounds.extents.x, 0, 0));
            Vector3 y = matrix.MultiplyVector(new Vector3(0, bounds.extents.y, 0));
            Vector3 z = matrix.MultiplyVector(new Vector3(0, 0, bounds.extents.z));
            var collider = gameObject.AddComponent<BoxCollider>();
            collider.center = matrix.MultiplyPoint3x4(bounds.center);
            collider.size = 2f * new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
                Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
            collider.isTrigger = false;
        }

        public void Configure(Material material, Sprite sprite, Material secretMaterial, Sprite secretSprite, bool secret)
        {
            _realMaterial = material;
            _realSprite = sprite;
            _secretMaterial = secretMaterial;
            _secretSprite = secretSprite;
            IsSecret.Value = secret;
            RefreshVisual(secret);
        }
        public void UpdateSlotAfterShuffle(int newSlotIndex, bool updateImmediatePose = true)
        {
            SlotIndex = newSlotIndex;
            if (updateImmediatePose)
                RefreshPose();
        }

        private void RefreshVisual(bool secret)
        {
            if (meshRenderer != null) meshRenderer.sharedMaterial = secret ? _secretMaterial : _realMaterial;
            if (spriteRenderer != null) spriteRenderer.sprite = secret ? _secretSprite : _realSprite;
        }

        internal void ShowRejectedFeedback()
        {
            if (spriteRenderer == null || _returned) return;
            if (!_feedbackActive) _feedbackColor = spriteRenderer.color;
            _feedbackActive = true;
            _feedbackTime = .18f;
            spriteRenderer.color = new Color(1f, .35f, .35f, _feedbackColor.a);
        }

        internal bool AdvanceRejectedFeedback(float deltaTime)
        {
            if (_feedbackTime <= 0 || _returned) return false;
            _feedbackTime -= deltaTime;
            if (_feedbackTime <= 0) { ClearRejectedFeedback(); return false; }
            return true;
        }

        internal void ClearRejectedFeedback()
        {
            if (_feedbackActive && spriteRenderer != null) spriteRenderer.color = _feedbackColor;
            _feedbackActive = false;
            _feedbackTime = 0;
        }

        public void SetSize(float size) => CachedTransform.localScale =
            new Vector3(_initialScale.x, _initialScale.y, _initialScale.z * size);

        /// <summary>
        /// Hiệu ứng nhún nảy (Squash & Stretch) nhẹ khi Cube nhận một lát Slice từ băng chuyền,
        /// học theo hiệu ứng DOPunchScale(new Vector3(0.05f, 0.05f, 0.05f), 0.1f) của bản gốc.
        /// </summary>
        internal void PlayReceiveFeedback()
        {
            if (!Application.isPlaying) return;
            _receiveFeedbackMotion.TryCancel();
            Vector3 currentScale = CachedTransform.localScale;
            _receiveFeedbackMotion = LMotion.Punch.Create(currentScale, new Vector3(0.05f, 0.05f, 0.05f), 0.1f)
                .WithFrequency(5)
                .WithScheduler(MotionScheduler.UpdateIgnoreTimeScale)
                .BindToLocalScale(CachedTransform)
                .AddTo(this);
        }

        public void OnRent() => _returned = false;
        public void OnReturn()
        {
            _receiveFeedbackMotion.TryCancel();
            CancelSwapMotion();
            ClearRejectedFeedback();
            Box = null;
            Type = SliceCount = NumLock = GroupKeyId = 0;
            SlotIndex = -1;
            IsFixed = false;
            _layout = null;
            if (_animation != null) _animation.Stop();
            _returned = true;
            CachedTransform.localScale = _initialScale;
            IsSecret.Value = false;
        }

        private void OnDestroy()
        {
            _receiveFeedbackMotion.TryCancel();
            CancelSwapMotion();
            _secretSubscription?.Dispose();
            IsSecret.Dispose();
        }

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
        public void SetIcon(Sprite icon) => spriteRenderer.sprite = icon;
        public void SetRealMaterial(Material material) => _realMaterial = material;
        public void SetRealSprite(Sprite sprite) => _realSprite = sprite;

        public Action<Cube> ReturnAction { get; set; }


        [Button]
        public void TestAnimation(string clipName)
        {
            _animation.clip = _animation.GetClip(clipName);
            _animation.Play();
        }
    }
}
