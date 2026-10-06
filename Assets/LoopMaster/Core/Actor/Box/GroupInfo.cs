using System.Collections.Generic;

namespace LoopMaster.Core.Actor.Box
{
    public class GroupInfo
    {
        public int Id;
        public int LockedByColor;
        public List<int> BoxIndexes;
        public bool IsLocked;
    }
}