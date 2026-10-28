using R3;
using UnityEngine;

namespace LoopMaster.Development.Scripts.Input
{
    public interface ITouch
    {
        public bool IsActive { get; set; }
        public ReactiveCommand<Vector2> OnTouch { get; }
    }
}