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

        public void SetMaterialLock(Material material)
        {
            meshRenderer.sharedMaterial = material;
        }

        public async UniTaskVoid UnlockBox()
        {
            animation.Play();
            await UniTask.Delay(TimeSpan.FromSeconds(timeToUnlock));
            Destroy(gameObject);
        }
    }
}