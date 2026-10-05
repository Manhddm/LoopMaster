using System.Collections.Generic;
using LoopMaster.Scripts.Core;
using UnityEngine;

namespace LoopMaster.Scripts.Gameplay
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