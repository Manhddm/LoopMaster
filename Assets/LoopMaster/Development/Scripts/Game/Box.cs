using System.Collections.Generic;
using LoopMaster.Core.Actor.Box;
using UnityEngine;

namespace LoopMaster.Development.Scripts.Game
{
    public class Box : MonoBehaviour
    {
        [SerializeField] private Transform cubeParent;
        public Transform CubeParent => cubeParent;
        private BoxInfo _info;
        [HideInInspector]public List<Cube> Cubes;
        private Cube _finishCube;


        public Cube CreateCube()
        {
            return null;
        }
    }
}