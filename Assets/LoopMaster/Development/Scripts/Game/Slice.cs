using System;
using LoopMaster.Core.Actor.Slice;
using LoopMaster.Scripts.Pools;
using UnityEngine;
using uPools;

namespace LoopMaster.Development.Scripts.Game
{
    public class Slice : MonoBehaviour, IReturnable<Slice>
    {
        [SerializeField] private MeshRenderer meshRenderer;
        public SliceRuntime SliceRuntime { get; set; }
        public Transform CachedTransform { get; private set; }

        private void Awake() => CachedTransform = transform;
        public void OnRent() { }
        public void OnReturn() => SliceRuntime = null;

        public void SetMaterial(Material material)
        {
            meshRenderer.sharedMaterial = material;
        }
        public void ReturnToPool()
        {
            ReturnAction?.Invoke(this);
        }

        public Action<Slice> ReturnAction { get; set; }
    }
}
