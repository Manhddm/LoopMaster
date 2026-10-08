using System;
using LoopMaster.Scripts.Pools;
using Sirenix.OdinInspector;
using UnityEngine;

namespace LoopMaster.Development.Scripts.Game.Cubes
{
    public class CubeFinish : MonoBehaviour, IReturnable<CubeFinish>
    {
        [SerializeField] private SkinnedMeshRenderer skinnedMeshRenderer;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private UnityEngine.Animation animation;

        public void SetMaterial(Material material)
        {
            skinnedMeshRenderer.sharedMaterial = material;
        }
        public void ActiveSprite(bool isActive)
        {
            spriteRenderer.gameObject.SetActive(isActive);
        }
        [Button]
        public void PlayAnimation()
        {
            animation.Play();
        }
        public void ReturnToPool()
        {
            ReturnAction?.Invoke(this);
        }

        public Action<CubeFinish> ReturnAction { get; set; }
    }
}