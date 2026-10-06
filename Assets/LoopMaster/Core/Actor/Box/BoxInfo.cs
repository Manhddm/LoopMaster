using System.Collections.Generic;
using LoopMaster.Core.Actor.Cube;
using LoopMaster.Scripts.Gameplay;
using UnityEngine;

namespace LoopMaster.Core.Actor.Box
{
    public class BoxInfo
    {
        List<CubeInfo> CubeInfos;
        Vector3 Pos;
        Vector3 Rotation;
        int LockColor;
        int NumLock;
        int LimitedColor;
        bool IsAdjacentLocked;
        bool IsEnterOnly;
        int PathIndex;
        BoxState State;
        int LastPopupType;
        bool IsLastUnlockSecret;
        // GroupInfo GroupInfo;
        BoxType BoxType;
    }

    public enum BoxState
    {
        Free = 0,
        OnPopup = 1,
        OnPush = 2,
        OnUnlocking = 3
    }
}