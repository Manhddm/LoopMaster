using System;
using UnityEngine;

namespace LoopMaster.Development.Scripts.Input
{
    public sealed class GameplayInputSettings
    {
        public int LayerMask { get; }
        public float RaycastDistance { get; }
        public GameplayInputSettings(int layerMask = Physics.DefaultRaycastLayers, float raycastDistance = 1000f)
        {
            if (raycastDistance <= 0 || float.IsNaN(raycastDistance) || float.IsInfinity(raycastDistance))
                throw new ArgumentOutOfRangeException(nameof(raycastDistance));
            LayerMask = layerMask;
            RaycastDistance = raycastDistance;
        }
    }
}
