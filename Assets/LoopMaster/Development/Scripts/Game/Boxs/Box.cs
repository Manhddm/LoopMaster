using System.Collections.Generic;
using LoopMaster.Core.Actor.Box;
using LoopMaster.Development.Scripts.Game.Cubes;
using UnityEngine;

namespace LoopMaster.Development.Scripts.Game.Boxs
{
    public class Box : MonoBehaviour
    {
        [SerializeField] private Transform cubeParent;
        [SerializeField] private int lockColorId;
        public Transform CubeParent => cubeParent;
        public BoxRuntime Runtime { get; private set; }
        [HideInInspector]public List<Cube> Cubes;

        public void Bind(BoxRuntime runtime)
        {
            Runtime = runtime;
            lockColorId = runtime.LockColor;
        }
        
        
    }
}
