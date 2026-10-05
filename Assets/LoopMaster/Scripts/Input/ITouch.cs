using R3;
using UnityEngine;

namespace LoopMaster.Scripts.Input
{
    public interface ITouch
    {
        public bool IsActive { get; set; }
        public ReactiveCommand<Vector3> OnTouch { get; }
    }
}