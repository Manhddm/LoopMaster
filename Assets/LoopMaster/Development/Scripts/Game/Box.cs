using System.Collections.Generic;
using LoopMaster.Core.Actor.Box;
using UnityEngine;

namespace LoopMaster.Scripts.Gameplay
{
    public class Box : MonoBehaviour
    {
        private BoxInfo _info;
        public List<Cube> Cubes;
        private Cube _finishCube;


        public Cube CreateCube()
        {
            return null;
        }
    }
}