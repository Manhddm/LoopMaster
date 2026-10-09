using LoopMaster.Development.Scripts.Game.Boxs;
using UnityEngine;
using VitalRouter;

namespace LoopMaster.Development.Scripts.Game.Command
{
    public struct DoneBoxCommand : ICommand
    {
        public Box Box;
        public Vector3 Position;
        public Quaternion Rotation;
    }
}
