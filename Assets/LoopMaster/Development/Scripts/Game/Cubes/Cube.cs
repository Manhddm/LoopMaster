using System;
using LoopMaster.Core.Actor.Cube;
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
        public Boxs.Box Box { get; set; }
        private Material _realMaterial;
        private Sprite _realSprite;
        private Material _secretMaterial;
        private Sprite _secretSprite;
        private IDisposable _secretSubscription;
        private Vector3 _initialScale;
        public Transform CachedTransform { get; private set; }
        public CubeRunTime CubeRunTime { get; set; }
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

        public void OnRent() { }
        public void OnReturn()
        {
            Box = null;
            CubeRunTime = null;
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
            ReturnAction?.Invoke(this);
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
