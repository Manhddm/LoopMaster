using LoopMaster.Development.Scripts.Game.Boxs;
using UnityEngine;

namespace LoopMaster.Development.Scripts.Game.Factory.Box
{
    public interface IBoxNumLockFactory
    {
        BoxNumLock Create(Transform parent, Camera camera, Vector3 localPosition, Vector3 rotation, int boxId, int count);
    }
}
