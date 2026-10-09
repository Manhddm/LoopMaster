using System;
using LoopMaster.Core.Actor.Path;
using LoopMaster.Core.Domain;
using LoopMaster.Development.Scripts.Game.Boxs;
using LoopMaster.Development.Scripts.Game.Map;
using LoopMaster.Scripts.Pools;
using UnityEngine;
using uPools;

namespace LoopMaster.Development.Scripts.Game
{
    public class Slice : MonoBehaviour, IReturnable<Slice>, IPoolCallbackReceiver
    {
        public const int PerCube = 10;
        [SerializeField] private MeshRenderer meshRenderer;
        [SerializeField] private float offsetY = 0.45f;
        public Transform CachedTransform { get; private set; }
        public int Type { get; private set; }
        public int ColorId => Type > 200 ? Type - 200 : Type > 100 ? Type - 100 : Type;
        public PathRuntime Path { get; internal set; }
        public Box Source { get; private set; }
        public Box Target { get; internal set; }
        public float Distance { get; internal set; }
        public float Travelled { get; internal set; }
        public float ReceiveTime { get; internal set; }
        public float EmissionTime { get; internal set; }
        public int SlotIndex { get; internal set; }
        public SliceLocation Location { get; internal set; }
        internal long GatePassOrder;
        private bool _returned;
        private Vector3 _initialScale;
        private void Awake()
        {
            CachedTransform = transform;
            _initialScale = CachedTransform.localScale;
        }
        public void OnRent() => _returned = false;
        public void OnReturn()
        {
            ResetState();
            CachedTransform.localScale = _initialScale;
            _returned = true;
        }

        internal void BeginEmission(int type, Box source, int slotIndex)
        {
            Type = type;
            Source = source;
            Target = null;
            Path = source.Path;
            Distance = Path.Wrap(source.PortDistance);
            SlotIndex = slotIndex;
            Travelled = ReceiveTime = EmissionTime = 0;
            GatePassOrder = 0;
            Location = SliceLocation.Emitting;
            gameObject.SetActive(true);
        }

        internal void BeginReceive(Box target)
        {
            Target = target;
            SlotIndex = target.ReserveSlice(ColorId);
            Distance = target.PortDistance;
            ReceiveTime = 0;
            Location = SliceLocation.Receiving;
        }

        internal void Deactivate()
        {
            ResetState();
            gameObject.SetActive(false);
        }

        private void ResetState()
        {
            Type = 0;
            Path = null;
            Source = Target = null;
            Distance = Travelled = ReceiveTime = EmissionTime = 0;
            SlotIndex = -1;
            GatePassOrder = 0;
            Location = SliceLocation.Inactive;
        }

        internal void UpdatePose(MapBuilder layout)
        {
            if (Location == SliceLocation.Inactive) return;
            Path.GetPose(Distance, out Vector3 position, out Vector3 tangent);
            Vector3 localPosition = position + Vector3.up * offsetY;
            tangent.y = 0;
            Quaternion localRotation = tangent.sqrMagnitude > .00001f
                ? Quaternion.LookRotation(tangent, Vector3.up) : Quaternion.identity;
            if (Location == SliceLocation.Emitting)
            {
                float progress = Mathf.Clamp01(EmissionTime / PuzzleSession.EmissionDuration);
                Vector3 start = layout.GeneratedRoot.InverseTransformPoint(layout.GetSliceWorldPosition(Source, SlotIndex));
                localPosition = Vector3.Lerp(start, localPosition, progress);
                localPosition.y += 4 * .6f * progress * (1 - progress);
                Quaternion startRotation = Quaternion.Inverse(layout.GeneratedRoot.rotation) * Source.transform.rotation;
                localRotation = Quaternion.Slerp(startRotation, localRotation, progress);
            }
            else if (Location == SliceLocation.Receiving)
            {
                float progress = Mathf.Clamp01(ReceiveTime / PuzzleSession.ReceiveDuration);
                progress = progress * progress * (3 - 2 * progress);
                Vector3 target = layout.GeneratedRoot.InverseTransformPoint(layout.GetSliceWorldPosition(Target, SlotIndex));
                localPosition = Vector3.Lerp(localPosition, target, progress);
                Quaternion targetRotation = Quaternion.Inverse(layout.GeneratedRoot.rotation) * Target.transform.rotation;
                localRotation = Quaternion.Slerp(localRotation, targetRotation, progress);
            }
            CachedTransform.SetLocalPositionAndRotation(localPosition, localRotation);
        }

        public void SetMaterial(Material material) => meshRenderer.sharedMaterial = material;
        public void ReturnToPool()
        {
            if (_returned) return;
            _returned = true;
            try { ReturnAction?.Invoke(this); }
            catch (ObjectDisposedException)
            {
                OnReturn();
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
            }
        }
        public Action<Slice> ReturnAction { get; set; }
    }
    public enum SliceLocation { Inactive, OnPath, Receiving, Emitting }
}
