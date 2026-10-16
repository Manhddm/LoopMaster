using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace LoopMaster.Development.Scripts.Game.Boxs
{
    public class BoxLock : MonoBehaviour
    {
        [SerializeField] private List<MeshRenderer> meshRenderers;
        [SerializeField] private UnityEngine.Animation animation;
        [SerializeField] private float timeToUnlock;
        public int ColorId { get; set; }
        private bool _isUnlocking;

        public void SetMaterialLock(Material material)
        {
            foreach (var meshRenderer in meshRenderers)
            {
                meshRenderer.sharedMaterial = material;
            }
        }

        public async UniTaskVoid UnlockBox()
        {
            if (_isUnlocking) return;
            _isUnlocking = true;
            if (animation != null) animation.Play();
            await UniTask.WaitUntil(() => !animation.isPlaying, cancellationToken: this.GetCancellationTokenOnDestroy());
        }
    }
}
