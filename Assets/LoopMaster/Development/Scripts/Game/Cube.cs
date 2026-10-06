using System;
using LoopMaster.Scripts.Pools;
using UnityEngine;

namespace LoopMaster.Development.Scripts.Game
{
    public class Cube : MonoBehaviour, IReturnable<Cube>
    {
        [SerializeField] private SkinnedMeshRenderer meshRenderer;
        [SerializeField] private SpriteRenderer spriteRenderer;
        public Box Box { get; set; }
        private Material _realMaterial;
        public Material Material 
        {
            get => meshRenderer.material;
            set => meshRenderer.material = value;
        }
        public void ReturnToPool()
        {
            ReturnAction?.Invoke(this);
        }
        public void SetIcon(Sprite icon) => spriteRenderer.sprite = icon;
        public void SetRealMaterial(Material material) => _realMaterial = material;

        public Action<Cube> ReturnAction { get; set; }
    }
}