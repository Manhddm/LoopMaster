using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace LoopMaster.Development.Scripts.Game.Boxs
{
    public class BoxLock : MonoBehaviour
    {
        [SerializeField] private MeshRenderer meshRenderer;
        [SerializeField] private UnityEngine.Animation animation;
        [SerializeField] private float timeToUnlock;
        public int ColorId { get; set; }
        private bool _isUnlocking;

        public void SetMaterialLock(Material material)
        {
            meshRenderer.sharedMaterial = material;
        }

        public async UniTaskVoid UnlockBox()
        {
            if (_isUnlocking) return;
            _isUnlocking = true;
            if (animation != null) animation.Play();
            try
            {
                await UniTask.Delay(TimeSpan.FromSeconds(timeToUnlock),
                    cancellationToken: this.GetCancellationTokenOnDestroy());
                Destroy(gameObject);
            }
            catch (OperationCanceledException) { } // Clearing/reloading the map cancels this effect.
        }
    }
}
