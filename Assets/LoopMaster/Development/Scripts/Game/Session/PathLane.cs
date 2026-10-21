using System;
using LoopMaster.Core.Actor.Path;
using LoopMaster.Development.Scripts.Game.Boxs;

namespace LoopMaster.Development.Scripts.Game.Session
{
    /// <summary>
    /// Holds runtime simulation and traffic state for a specific path during gameplay.
    /// Pure geometry remains in <see cref="PathRuntime"/> in Core.
    /// </summary>
    public sealed class PathLane
    {
        public PathRuntime Path { get; }
        public int Occupied { get; internal set; }
        public int Reserved { get; internal set; }
        public Box EmittingBox { get; internal set; }

        public PathLane(PathRuntime path)
        {
            Path = path ?? throw new ArgumentNullException(nameof(path));
        }

        public void Reset()
        {
            Occupied = 0;
            Reserved = 0;
            EmittingBox = null;
        }
    }
}
