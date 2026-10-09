using System;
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
        private Vector3 _initialScale;
        public Transform CachedTransform { get; private set; }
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
            SetSize(FillRatio);
            if (_layout != null && Box != null)
                CachedTransform.SetPositionAndRotation(_layout.GetFilledCubeWorldPosition(Box, this), Box.transform.rotation);
        }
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
            _secretSubscription = IsSecret.Subscribe(RefreshVisual);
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

        private void RefreshVisual(bool secret)
        {
            if (meshRenderer != null) meshRenderer.sharedMaterial = secret ? _secretMaterial : _realMaterial;
            if (spriteRenderer != null) spriteRenderer.sprite = secret ? _secretSprite : _realSprite;
        }

        public void SetSize(float size) => CachedTransform.localScale =
            new Vector3(_initialScale.x, _initialScale.y, _initialScale.z * size);

        public void OnRent() => _returned = false;
        public void OnReturn()
        {
            Box = null;
            Type = SliceCount = NumLock = GroupKeyId = 0;
            SlotIndex = -1;
            IsFixed = false;
            _layout = null;
            _animation?.Stop();
            _returned = true;
            CachedTransform.localScale = _initialScale;
            IsSecret.Value = false;
        }

        private void OnDestroy()
        {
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
