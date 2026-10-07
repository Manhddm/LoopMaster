using System;
using LoopMaster.Scripts.Pools;
using UnityEngine;

namespace LoopMaster.Development.Scripts.Game
{
    public class Slice : MonoBehaviour, IReturnable<Slice>
    {
        public void ReturnToPool()
        {
            ReturnAction?.Invoke(this);
        }

        public Action<Slice> ReturnAction { get; set; }
    }
}