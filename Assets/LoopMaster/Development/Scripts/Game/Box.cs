using System.Collections.Generic;
using LoopMaster.Core.Actor.Box;
using UnityEngine;

namespace LoopMaster.Development.Scripts.Game
{
    public class Box : MonoBehaviour
    {
        [SerializeField] private Transform cubeParent;
        public Transform CubeParent => cubeParent;
        public BoxRuntime Runtime { get; private set; }
        [HideInInspector]public List<Cube> Cubes;
        public void Bind(BoxRuntime runtime) => Runtime = runtime;
    }
}
