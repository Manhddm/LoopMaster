namespace LoopMaster.Core.Actor.Box
{
    public readonly struct BoxRoute
    {
        public readonly int PathId;
        public readonly float Distance;
        public BoxRoute(int pathId, float distance) { PathId = pathId; Distance = distance; }
    }
}
