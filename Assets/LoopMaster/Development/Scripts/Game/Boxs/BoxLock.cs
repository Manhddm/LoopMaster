using UnityEngine;

namespace LoopMaster.Development.Scripts.Game.Boxs
{
    public class BoxLock : MonoBehaviour
    {
        [SerializeField] private MeshRenderer meshRenderer;
        public int ColorId { get; set; }

        public void SetMaterialLock(Material material)
        {
            meshRenderer.sharedMaterial = material;
        }

        public void UnlockBox()
        {
            Destroy(gameObject);
        }
    }
}