using System;
using LoopMaster.Scripts.Pools;
using Sirenix.OdinInspector;
using UnityEngine;
using uPools;

namespace LoopMaster.Development.Scripts.Game.Cubes
{
    public class CubeFinish : MonoBehaviour, IReturnable<CubeFinish>, IPoolCallbackReceiver
    {
        [SerializeField] private SkinnedMeshRenderer skinnedMeshRenderer;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private UnityEngine.Animation animation;
        private bool _returned;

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
            if (_returned) return;
            _returned = true;
            try { ReturnAction?.Invoke(this); }
            catch (ObjectDisposedException)
            {
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
            }
        }

        public void OnRent() => _returned = false;
        public void OnReturn()
        {
            _returned = true;
            if (animation != null) animation.Stop();
            if (spriteRenderer != null) spriteRenderer.gameObject.SetActive(false);
        }

        public Action<CubeFinish> ReturnAction { get; set; }
    }
}
