using System;
using LoopMaster.Scripts.Pools;
using R3;
using UnityEngine;

namespace LoopMaster.Development.Scripts.Game
{
    public class Cube : MonoBehaviour, IReturnable<Cube>
    {
        [SerializeField] private SkinnedMeshRenderer meshRenderer;
        [SerializeField] private SpriteRenderer spriteRenderer;
        public Box Box { get; set; }
        private Material _realMaterial;
        private Sprite _realSprite;
        public Material Material 
        {
            get => meshRenderer.material;
            set => meshRenderer.material = value;
        }

        public ReactiveProperty<bool> IsSecret = new();

        private void Start()
        {
            IsSecret.Subscribe(isSecret =>
            {
                if (isSecret)
                {
                    meshRenderer.material = Material;
                }
                else
                {
                    meshRenderer.material = _realMaterial;
                    spriteRenderer.sprite = _realSprite;
                }
            });
        }

        public void ReturnToPool()
        {
            ReturnAction?.Invoke(this);
        }
        public void SetIcon(Sprite icon) => spriteRenderer.sprite = icon;
        public void SetRealMaterial(Material material) => _realMaterial = material;
        public void SetRealSprite(Sprite sprite) => _realSprite = sprite;

        public Action<Cube> ReturnAction { get; set; }
    }
}